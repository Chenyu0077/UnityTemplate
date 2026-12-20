using FairyGUI;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GameScripts.UI
{
    /// <summary>
    /// 把 FairyGUI 的 <see cref="StageCamera"/> 配置成世界相机的 Overlay。
    /// <para>两个 URP Base 相机按 depth 先后渲染时，后渲染的 UI 相机会用默认背景清掉世界画面；
    /// 因此 UI 相机必须是 Overlay，并加入世界相机的 camera stack（深度清理交给 URP）。</para>
    /// </summary>
    public static class StageCameraOverlay
    {
        private static Camera _world;
        private static Camera _stage;

        /// <summary>幂等：世界相机与 StageCamera 未变化时直接返回。</summary>
        public static void Apply(Camera worldCamera)
        {
            if (worldCamera == null) return;

            StageCamera.CheckMainCamera();
            Camera stage = StageCamera.main;
            if (stage == null || stage == worldCamera) return;

            // UI 由 StageCamera 渲染；世界相机必须排除 UI 层，否则同一份 FGUI 会再画一遍（缩小/错位）。
            int uiLayer = LayerMask.NameToLayer(StageCamera.LayerName);
            if (uiLayer >= 0) worldCamera.cullingMask &= ~(1 << uiLayer);

            if (_world == worldCamera && _stage == stage
                && stage.GetUniversalAdditionalCameraData()?.renderType == CameraRenderType.Overlay)
                return;

            UniversalAdditionalCameraData stageData = stage.GetUniversalAdditionalCameraData();
            UniversalAdditionalCameraData worldData = worldCamera.GetUniversalAdditionalCameraData();
            if (stageData == null || worldData == null) return;

            stageData.renderType = CameraRenderType.Overlay;
            stage.clearFlags = CameraClearFlags.Depth;
            stage.depth = 100;
            if (worldData.cameraStack != null && !worldData.cameraStack.Contains(stage))
                worldData.cameraStack.Add(stage);

            _world = worldCamera;
            _stage = stage;
        }
    }
}
