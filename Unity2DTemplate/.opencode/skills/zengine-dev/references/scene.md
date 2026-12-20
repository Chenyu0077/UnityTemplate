<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 场景管理 — SceneManager

**命名空间**：`ZEngine.Manager.Scene`  
**依赖**：`ResourceManager`、`LogManager`  
**说明**：主场景 + 附加场景的统一管理，内部封装 `AssetScene`（基于 `ResourceManager.LoadSceneAsync`）。

### 方法

| 方法 | 说明 |
|------|------|
| `ChangeMainScene(string location, bool suspendLoad = false, LocalPhysicsMode physicsMode = None, Action<SceneHandle> finishedCallback = null, Action<int> progressCallback = null)` | 切换主场景，之前的主场景与所有附加场景会被卸载 |
| `LoadAdditionScene(string location, bool suspendLoad, LocalPhysicsMode physicsMode = None, Action<SceneHandle> finishedCallback = null, Action<int> progressCallback = null)` | 在当前主场景上加载附加场景（重复加载会警告并忽略） |
| `UnLoadAdditionScene(string location)` | 卸载指定附加场景 |
| `GetSceneLoadProgress(string location)` | 获取场景加载进度（0~100），场景不存在返回 0 |
| `CheckSceneIsDone(string location)` | 场景是否加载完毕，不存在返回 false |

### AssetScene

| 成员 | 说明 |
|------|------|
| `Location` | 场景资源地址 |
| `Progress` | 加载进度（0~100） |
| `IsDone` | 是否加载完毕 |
| `Load(bool isAdditive, bool suspendLoad, Action<SceneHandle> finished, Action<int> progress)` | 异步加载场景 |
| `UnLoad()` | 卸载场景 |

### 示例

```csharp
// 切换主场景
SceneManager.Instance.ChangeMainScene("Scenes/MainCity", suspendLoad: false,
    finishedCallback: handle => Debug.Log("主场景加载完成"));

// 加载附加场景（小地图/UI 场景）
SceneManager.Instance.LoadAdditionScene("Scenes/UIOverlay", suspendLoad: false);

// 卸载附加场景
SceneManager.Instance.UnLoadAdditionScene("Scenes/UIOverlay");
```

---

