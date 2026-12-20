<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 资源管理 — ResourceManager

**命名空间**：`ZEngine.Manager.Resource`  
**底层**：YooAsset  
**注意**：所有 `location` 参数均为相对于 `locationRoot` 的相对路径，不能为空；底层使用 `YooAssets.LoadAssetAsync<T>`（默认包）。

### 初始化（GameLauncher 中）

```csharp
// 创建 Manager 时必须传入 YooAsset 初始化参数
var initParameters = new EditorSimulateModeParameters(); // 或 Offline/Host/WebPlayModeParameters
ZEngineMain.CreateManager<ResourceManager>(initParameters);

// 异步初始化（开始游戏前必须等待完成）
var op = ResourceManager.Instance.InitializeAsync(
    out var package, locationRoot: GameAssetPaths.AssetRoot, packageName: "DefaultPackage");
await op;
```

### 资源加载

| 方法 | 返回 | 说明 |
|------|------|------|
| `LoadAssetAsync<T>(string location)` | `UniTask<AssetHandle>` | 异步加载资源（`T : UnityEngine.Object`） |
| `LoadAssetAsync(Type type, string location)` | `UniTask<AssetHandle>` | 按 Type 异步加载 |
| `LoadAssetSync<T>(string location)` | `AssetHandle` | 同步加载 |
| `LoadAssetSync(Type type, string location)` | `AssetHandle` | 按 Type 同步加载 |
| `LoadSubAssetsAsync<T>(string location)` | `UniTask<SubAssetsHandle>` | 异步加载子资源集合 |
| `LoadSubAssetsAsync(Type type, string location)` | `UniTask<SubAssetsHandle>` | 按 Type 异步加载子资源 |
| `LoadSubAssetsSync<T>(...)` / `LoadSubAssetsSync(Type, ...)` | `SubAssetsHandle` | 同步加载子资源 |

### 场景加载

| 方法 | 说明 |
|------|------|
| `LoadSceneAsync(string location, LoadSceneMode mode = Single, LocalPhysicsMode physics = None, bool suspendLoad = true, uint priority = 0)` | 异步加载场景，返回 `UniTask<SceneHandle>` |
| `LoadSceneSync(string location, LoadSceneMode mode = Single, LocalPhysicsMode physics = None)` | 同步加载场景，返回 `SceneHandle` |

### 资源更新（热更新流程）

| 方法 | 说明 |
|------|------|
| `RequestPackageVersion()` | 异步请求远端包版本号，返回 `UniTask<string>` |
| `UpdatePackageManifestAsync(string version)` | 异步更新资源清单 |
| `DownLoadPackageFiles()` | 异步下载所有待更新资源文件 |
| `DownLoadPackageFiles(Action<float, long, long> onProgress)` | 带进度回调下载（`progress` 0~1, `downloadedBytes`, `totalBytes`） |
| `IsNeedDownLoadFromRemote(string location)` | 判断指定资源是否需要从远端下载 |
| `GetBoundleInfos(string[] tags)` | 获取带标签的资源信息列表（`AssetInfo[]`，注意方法名 `Boundle`） |

### 资源释放

| 方法 | 说明 |
|------|------|
| `Release(AssetHandle handle)` | 释放单个资源句柄 |
| `UnloadUnusedAssets()` | 异步卸载引用计数为 0 的资源 |
| `ForceUnloadAllAssets()` | 异步强制卸载所有资源 |

### 示例

```csharp
// 异步加载 Prefab
var handle = await ResourceManager.Instance.LoadAssetAsync<GameObject>("UI/MainPanel");
var go = GameObject.Instantiate(handle.AssetObject as GameObject);

// 释放句柄（GameObject 销毁后调用）
ResourceManager.Instance.Release(handle);
```

---

