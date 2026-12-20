using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YooAsset;
using ZEngine.Config;
using ZEngine.Core;
using ZEngine.Manager.Audio;
using ZEngine.Manager.Event;
using ZEngine.Manager.Http;
using ZEngine.Manager.Log;
using ZEngine.Manager.Mouse;
using ZEngine.Manager.Network;
using ZEngine.Manager.Pool;
using ZEngine.Manager.Resource;
using ZEngine.Manager.Scene;
using ZEngine.Manager.Timer;
using ZEngine.Manager.UI;
using ZEngine.Manager.UI.UGUI;
using ZEngine.Module.Archive;
using ZEngine.Module.Collider2D;
using GameScripts.UI;

namespace GameScripts.Core
{
    [DefaultExecutionOrder(-1000)]
    public class GameLauncher : MonoBehaviour
    {
        // 保留序列化字段以兼容已有场景；实际模式在 Awake 按运行环境确定。
        public EPlayMode PlayMode = EPlayMode.EditorSimulateMode;

        private GameMain _gameMain;
        private bool _destroyed;
        public bool IsReady { get; private set; }

        /// <summary>当前启动器实例；工程里只有一个常驻 GameLauncher。</summary>
        public static GameLauncher Instance { get; private set; }

        /// <summary>模块注册表；初始化完成前为 null。</summary>
        public GameModuleRegistry Modules => _gameMain?.Modules;

        protected virtual void Awake()
        {
            Instance = this;
    #if UNITY_EDITOR
            PlayMode = EPlayMode.EditorSimulateMode;
    #else
            PlayMode = EPlayMode.OfflinePlayMode;
    #endif
            Application.runInBackground = true;
            // Keep the menu and modules available when a gameplay scene uses Single loading.
            DontDestroyOnLoad(gameObject);
            Application.backgroundLoadingPriority = ThreadPriority.High;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            ZEngineMain.Initialize(this);
            ZEngineMain.CreateManager<LogManager>();
        }

        protected virtual async void Start()
        {
            try
            {
                await InitializeResources();
                if (_destroyed) return;
                CreateManagers();
                // 注册 FairyGUI 发布的组件类型；必须早于任何 UI 创建。
                FGUIBinder.BindAll();
                // UI 相机必须是 Overlay，否则会清掉世界画面（见 StageCameraOverlay）。
                StageCameraOverlay.Apply(Camera.main);
                _gameMain = new GameMain();
                _gameMain.Run();
                IsReady = true;
                GameLog.Info("游戏初始化完成。");
            }
            catch (Exception error)
            {
                if (_destroyed) return;
                GameLog.Exception(error, nameof(GameLauncher));
            }
        }

        protected virtual void Update()
        {
            if (IsReady) _gameMain?.Update();
        }

        /// <summary>重置全部模块到“尚未开局”状态；新游戏、读档、回大厅时调用。返回失败模块数。</summary>
        public int ResetGame()
        {
            return IsReady && _gameMain != null ? _gameMain.Reset() : 0;
        }

        protected virtual void LateUpdate()
        {
            if (IsReady)
            {
                // FairyGUI 的 StageCamera 在首次打开 UI 时才创建，这里补做 Overlay 配置。
                StageCameraOverlay.Apply(Camera.main);
                _gameMain?.LateUpdate();
            }
        }

        protected virtual void FixedUpdate()
        {
            ZEngineMain.Update();
            if (IsReady) _gameMain?.FixedUpdate();
        }

        protected virtual void OnGUI() => ZEngineMain.DrawGUI();

        protected virtual void OnDestroy()
        {
            _destroyed = true;
            IsReady = false;
            if (ReferenceEquals(Instance, this)) Instance = null;
            try { _gameMain?.Destroy(); }
            finally
            {
                _gameMain = null;
                ZEngineMain.Destroy();
            }
        }

        private async UniTask InitializeResources()
        {
            const string packageName = "DefaultPackage";
            YooAssets.Initialize();
            InitializeParameters parameters;
    #if UNITY_EDITOR
            var buildResult = EditorSimulateModeHelper.SimulateBuild(packageName);
            parameters = new EditorSimulateModeParameters
            {
                EditorFileSystemParameters = FileSystemParameters.CreateDefaultEditorFileSystemParameters(buildResult.PackageRootDirectory)
            };
    #else
            parameters = new OfflinePlayModeParameters
            {
                BuildinFileSystemParameters = FileSystemParameters.CreateDefaultBuildinFileSystemParameters()
            };
    #endif
            ZEngineMain.CreateManager<ResourceManager>(parameters);
            var initialization = ResourceManager.Instance.InitializeAsync(out var package, GameAssetPaths.AssetRoot, packageName);
            await initialization;
            if (_destroyed) return;
            if (initialization.Status != EOperationStatus.Succeed)
                throw new InvalidOperationException("本地资源包初始化失败：" + initialization.Error);

            var version = package.RequestPackageVersionAsync();
            await version;
            if (_destroyed) return;
            if (version.Status != EOperationStatus.Succeed)
                throw new InvalidOperationException("读取内置资源版本失败：" + version.Error);

            var manifest = package.UpdatePackageManifestAsync(version.PackageVersion);
            await manifest;
            if (_destroyed) return;
            if (manifest.Status != EOperationStatus.Succeed)
                throw new InvalidOperationException("读取内置资源清单失败：" + manifest.Error);
        }

        private static void CreateManagers()
        {
            ZEngineMain.CreateManager<SceneManager>();
            ZEngineMain.CreateManager<AudioManager>();
            ZEngineMain.CreateManager<ObjectPoolManager>(new ObjectPoolManager.CreateParameters
            {
                DefaultInitCapacity = 0, DefaultMaxCapacity = 9999, DefaultDestroyTime = 5f
            });
            ZEngineMain.CreateManager<EventManager>();
            ZEngineMain.CreateManager<UIManager>();
            ZEngineMain.CreateManager<UUIManager>();
            ZEngineMain.CreateManager<TimerManager>();
            ZEngineMain.CreateManager<ColliderManager>();
            ZEngineMain.CreateManager<ArchiveManager>();
            ZEngineMain.CreateManager<HttpManager>();
            ZEngineMain.CreateManager<MouseManager>();
            ZEngineMain.CreateManager<NetworkManager>();
        }
    }
}
