<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 快速启动

参考项目实际 `GameLauncher` 的初始化顺序：

```csharp
// GameLauncher.cs（挂载到场景 GameObject 上）
using YooAsset;
using ZEngine.Core;
using ZEngine.Manager.Log;
using ZEngine.Manager.Resource;
using ZEngine.Manager.Pool;
using ZEngine.Manager.Event;
using ZEngine.Manager.Timer;
using ZEngine.Config;

public class GameLauncher : MonoBehaviour
{
    private void Awake()
    {
        // 1. 初始化 ZEngine，注入驱动 MonoBehaviour（必须最先调用）
        ZEngineMain.Initialize(this);

        // 2. 创建无依赖/低依赖 Manager（LogManager 必须最先创建）
        ZEngineMain.CreateManager<LogManager>();
        ZEngineMain.CreateManager<EventManager>();
        ZEngineMain.CreateManager<TimerManager>();
        ZEngineMain.CreateManager<SceneManager>();

        // 3. 带创建参数的 Manager
        ZEngineMain.CreateManager<ObjectPoolManager>(
            new ObjectPoolManager.CreateParameters
            {
                DefaultInitCapacity = 0,
                DefaultMaxCapacity  = 9999,
                DefaultDestroyTime  = 5f
            });
    }

    private async void Start()
    {
        // 4. 初始化资源包（YooAsset）
        YooAssets.Initialize();
        var initParameters = new EditorSimulateModeParameters(); // 或 Offline/Host/WebPlayModeParameters
        ZEngineMain.CreateManager<ResourceManager>(initParameters);

        var op = ResourceManager.Instance.InitializeAsync(
            out var package, locationRoot: GameAssetPaths.AssetRoot, packageName: "DefaultPackage");
        await op;

        // 5. 请求远端版本号 → 更新清单 → 下载资源（热更流程）
        string version = await ResourceManager.Instance.RequestPackageVersion();
        await ResourceManager.Instance.UpdatePackageManifestAsync(version);
        await ResourceManager.Instance.DownLoadPackageFiles();
    }

    private void FixedUpdate() => ZEngineMain.Update();
    private void OnGUI()       => ZEngineMain.DrawGUI();
    private void OnDestroy()   => ZEngineMain.Destroy();
}
```

---

