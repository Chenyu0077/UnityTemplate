using System;
using System.IO;
using System.Reflection;
using GameScripts.Core;
using GameScripts.Demo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GameScripts.Editor
{
    /// <summary>
    /// 新 3D 工程的一次性初始化工具：配置 URP 3D 管线、生成 Boot/示例场景、设置构建列表与产品信息。
    /// <para>可在编辑器菜单 ZEngineTools/初始化 3D 模板 重新执行；已存在的资产会复用。</para>
    /// <para>Boot 常驻透视相机、方向光与 GameLauncher；Demo 场景只放内容，以叠加方式加载。</para>
    /// </summary>
    public static class TemplateBootstrap
    {
        private const string SettingsDir = "Assets/Settings";
        private const string RendererAssetPath = SettingsDir + "/URP-3D-Renderer.asset";
        private const string PipelineAssetPath = SettingsDir + "/URP-3D.asset";
        private const string ScenesDir = "Assets/GameAssets/Scenes";
        private const string BootScenePath = ScenesDir + "/Boot.unity";
        private const string DemoScenePath = ScenesDir + "/Demo.unity";

        [MenuItem("ZEngineTools/初始化 3D 模板")]
        public static void Setup()
        {
            EnsureFolders();
            ConfigureRendering();
            CreateBootScene();
            CreateDemoScene();
            ConfigureBuildSettings();
            ConfigurePlayerSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            GenerateSolution();
            Debug.Log("[TemplateBootstrap] 3D 模板初始化完成。");
        }

        private static void EnsureFolders()
        {
            foreach (var dir in new[]
                     {
                         SettingsDir, ScenesDir, "Assets/GameAssets/Art/Shared/Textures",
                         "Assets/GameAssets/Art/Shared/Materials", "Assets/GameAssets/Art/Shared/Shaders",
                         "Assets/GameAssets/Art/Shared/Fonts", "Assets/GameAssets/Audio/Mixers",
                         "Assets/GameAssets/Configs/UI", "Assets/GameAssets/Prefabs",
                         "Assets/GameAssets/UI/FGUI"
                     })
            {
                if (!AssetDatabase.IsValidFolder(dir))
                {
                    string parent = Path.GetDirectoryName(dir)?.Replace('\\', '/');
                    string name = Path.GetFileName(dir);
                    if (!string.IsNullOrEmpty(parent)) AssetDatabase.CreateFolder(parent, name);
                }
            }
        }

        private static void ConfigureRendering()
        {
            // 模板从 2D 分支复制而来：先移除 2D 管线资产，避免两份设置同时存在。
            foreach (string stale in new[] { SettingsDir + "/URP-2D.asset", SettingsDir + "/URP-2D-Renderer.asset" })
                if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(stale) != null)
                    AssetDatabase.DeleteAsset(stale);

            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererAssetPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                rendererData.name = "URP-3D-Renderer";
                AssetDatabase.CreateAsset(rendererData, RendererAssetPath);
            }

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(rendererData);
                pipeline.name = "URP-3D";
                AssetDatabase.CreateAsset(pipeline, PipelineAssetPath);
            }

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(0, false);

            // 3D 默认按距离排序；2D 模板设置的 CustomAxis 在这里不需要。
            GraphicsSettings.transparencySortMode = TransparencySortMode.Default;
            GraphicsSettings.transparencySortAxis = new Vector3(0f, 0f, 1f);

            EditorUtility.SetDirty(pipeline);
            EditorUtility.SetDirty(rendererData);
        }

        private static void CreateBootScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = false;
            camera.fieldOfView = 55f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 500f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.09f, 0.12f);
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) camera.cullingMask &= ~(1 << uiLayer); // UI 由 FairyGUI StageCamera 渲染
            cameraObject.transform.position = new Vector3(0f, 14f, -14f);
            cameraObject.transform.rotation = Quaternion.Euler(45f, 0f, 0f);

            var lightObject = new GameObject("Directional Light", typeof(Light));
            var light = lightObject.GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.color = new Color(1f, 0.96f, 0.9f);
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var bootstrap = new GameObject("GameLauncher", typeof(GameLauncher));
            bootstrap.transform.position = Vector3.zero;

            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            EditorSceneManager.SaveScene(scene, BootScenePath);
            EditorSceneManager.CloseScene(scene, true);
        }

        private static void CreateDemoScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Demo 场景不建相机/EventSystem：它们由常驻的 Boot 场景提供，避免叠加加载后重复渲染。
            var demo = new GameObject("DemoScene", typeof(DemoScene));
            demo.transform.position = Vector3.zero;

            EditorSceneManager.SaveScene(scene, DemoScenePath);
            EditorSceneManager.CloseScene(scene, true);
        }

        private static void ConfigureBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BootScenePath, true),
                new EditorBuildSettingsScene(DemoScenePath, true)
            };
        }

        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "Template";
            PlayerSettings.productName = "Unity3DTemplate";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
        }

        /// <summary>校验 YooAsset 收集配置能生成模拟清单（编辑器模拟模式所需）。</summary>
        [MenuItem("ZEngineTools/验证资源收集")]
        public static void ValidateYooAsset()
        {
            try
            {
                var result = YooAsset.EditorSimulateModeHelper.SimulateBuild("DefaultPackage");
                Debug.Log("[TemplateBootstrap] YooAsset 模拟构建成功：" + result.PackageRootDirectory);
            }
            catch (Exception error)
            {
                Debug.LogError("[TemplateBootstrap] YooAsset 模拟构建失败：" + error);
            }
        }

        /// <summary>通过内部 SyncVS 重新生成 .sln/.csproj；失败只记录，不影响模板资产。</summary>
        private static void GenerateSolution()
        {
            try
            {
                var syncType = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.SyncVS");
                var method = syncType?.GetMethod("SyncSolution",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                method?.Invoke(null, null);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[TemplateBootstrap] 生成解决方案失败：" + error.Message);
            }
        }
    }
}
