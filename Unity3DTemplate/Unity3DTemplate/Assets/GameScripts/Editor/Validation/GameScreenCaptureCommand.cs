using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.Pipeline.Commands;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GameScripts.Editor.Validation
{
    /// <summary>
    /// 校验截图：把当前所有启用相机按 depth 依次渲染进同一张图，得到和屏幕一致的“世界 + FairyGUI 界面”合成画面。
    /// <para>包内 screenshot 只渲染单个相机，截世界会漏 UI、截 UI 会漏世界；功能验收统一走这个命令。</para>
    /// <para>渲染同步完成，不依赖 Game View 是否可见或 Unity 是否在前台。</para>
    /// </summary>
    public static class GameScreenCaptureCommand
    {
        private const string DefaultFolder = "Temp/pipeline-screenshots";

        [CliCommand("capture_game_screen", "Render every enabled camera into one composed PNG (world + UI).",
            MainThreadRequired = true)]
        public static GameScreenCaptureResult Capture(
            [CliArg("width", "Output width in px; 0 uses the Game view width.")] int width = 0,
            [CliArg("height", "Output height in px; 0 uses the Game view height.")] int height = 0,
            [CliArg("output", "PNG path (absolute, or relative to the project root). Defaults under Temp/pipeline-screenshots/.")]
            string output = "")
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                throw new InvalidOperationException("No GPU available (batchmode/headless); cannot capture.");

            Camera[] cameras = Camera.allCameras
                .Where(camera => camera != null && camera.enabled && camera.targetTexture == null
                                 && camera.targetDisplay == 0)
                // Overlay 相机由 Base 相机的 camera stack 渲染，单独再渲染会重复绘制 UI。
                .Where(camera => camera.GetUniversalAdditionalCameraData()?.renderType
                                 != CameraRenderType.Overlay)
                .OrderBy(camera => camera.depth)
                .ThenBy(camera => camera.GetInstanceID())
                .ToArray();
            if (cameras.Length == 0)
                throw new InvalidOperationException("No enabled screen camera to capture.");

            int captureWidth = width > 0 ? width : Mathf.Max(1, Screen.width);
            int captureHeight = height > 0 ? height : Mathf.Max(1, Screen.height);
            string path = ResolveOutput(output);
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");

            RenderTexture target = RenderTexture.GetTemporary(
                captureWidth, captureHeight, 24, RenderTextureFormat.ARGB32);
            RenderTexture previousActive = RenderTexture.active;
            var previousTargets = new RenderTexture[cameras.Length];
            try
            {
                for (int i = 0; i < cameras.Length; i++)
                {
                    previousTargets[i] = cameras[i].targetTexture;
                    cameras[i].targetTexture = target;
                }

                // 按 depth 顺序渲染：世界相机清屏，UI 相机（Depth only）在已有画面上叠加。
                foreach (Camera camera in cameras)
                    camera.Render();

                RenderTexture.active = target;
                var texture = new Texture2D(captureWidth, captureHeight, TextureFormat.RGB24, false);
                try
                {
                    texture.ReadPixels(new Rect(0, 0, captureWidth, captureHeight), 0, 0);
                    texture.Apply();
                    File.WriteAllBytes(path, texture.EncodeToPNG());
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(texture);
                }
            }
            finally
            {
                for (int i = 0; i < cameras.Length; i++)
                    if (cameras[i] != null) cameras[i].targetTexture = previousTargets[i];
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
            }

            return new GameScreenCaptureResult
            {
                success = true,
                path = path,
                width = captureWidth,
                height = captureHeight,
                cameras = cameras.Select(camera => camera.name).ToArray(),
            };
        }

        private static string ResolveOutput(string output)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            if (!string.IsNullOrWhiteSpace(output))
            {
                return Path.IsPathRooted(output)
                    ? output
                    : Path.GetFullPath(Path.Combine(projectRoot, output));
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            return Path.Combine(projectRoot, DefaultFolder, $"game_{stamp}.png");
        }
    }

    /// <summary>合成截图结果；路径供调用方直接读取。</summary>
    [Serializable]
    public sealed class GameScreenCaptureResult
    {
        public bool success;
        public string path;
        public int width;
        public int height;
        public string[] cameras;
    }
}
