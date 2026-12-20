<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 架构概述

ZEngine 采用 **Manager 单例 + 统一生命周期** 的架构。

```
MonoBehaviour (GameLauncher)
    └── ZEngineMain.Initialize()       ← 注入驱动 MonoBehaviour（自动 DontDestroyOnLoad）
    └── ZEngineMain.CreateManager<T>() ← 按依赖顺序注册各 Manager
    └── ZEngineMain.Update()           ← 每帧驱动所有 Manager
    └── ZEngineMain.Destroy()          ← 销毁所有 Manager
```

**核心设计原则**
- 所有 Manager 继承 `ManagerSingleton<T>`、实现 `IManager`，通过 `T.Instance` 单例访问；未创建即访问 `Instance` 会抛 `InvalidOperationException`
- Manager 创建时自动创建持久化根节点 `[Z][XXXManager]`（DontDestroyOnLoad）
- `CreateManager<T>` 必须传 `IManager` 派生类型，同一个类型只能创建一次，重复创建抛 `Exception`
- `priority` 越大，`OnUpdate` 越早执行（降序）；相等时按添加顺序执行
- 事件跨 Manager 通信通过 `EventManager` + `IEventMessage`（其继承自 `IReference`）
- 对象复用通过 `ReferencePool` 实现，实现 `IReference` 接口的类均可入池

**命名空间速查**

| 模块 | 命名空间 |
|------|---------|
| 核心（ZEngineMain / ManagerSingleton / IManager / ZEngineLog） | `ZEngine.Core` |
| 引用池 | `ZEngine.Reference` |
| 事件 | `ZEngine.Manager.Event` |
| 日志（LogManager） | `ZEngine.Manager.Log` |
| 日志配置 / 日志等级 / 上传负载（无命名空间） | 全局命名空间 |
| 计时器 | `ZEngine.Manager.Timer` |
| 资源 | `ZEngine.Manager.Resource` |
| 场景 | `ZEngine.Manager.Scene` |
| 对象池 | `ZEngine.Manager.Pool` |
| 网络 | `ZEngine.Manager.Network` |
| HTTP | `ZEngine.Manager.Http` |
| 音频 | `ZEngine.Manager.Audio` |
| 鼠标 | `ZEngine.Manager.Mouse` |
| 本地化 | `ZEngine.Manager.Localization` |
| UGUI | `ZEngine.Manager.UI.UGUI` |
| FGUI（UIManager / BaseView / BaseController / BaseModel / EUILayer） | `ZEngine.Manager.UI` |
| UGUI 基类 UBaseView | `ZEngine.Manager.UI`（注意不是 UGUI 命名空间） |
| 状态机 | `ZEngine.AI.FSM` |
| A* 寻路 | `MotionFramework.AI` |
| 输入 | `ZEngine.Module.Input` |
| 碰撞 | `ZEngine.Module.Collider2D` |
| 存档 | `ZEngine.Module.Archive` |
| 时间轴（TimelineAsset 等，无命名空间） | 全局命名空间 |
| 扩展方法（Enum / List / Vector3） | `ZEngine.Extension` |
| 结构扩展（ColorEx） | `ZEngine.StructEx` |
| 工具类（Math / Random / Hash / File / Path / Gizmos / Assembly） | `ZEngine.Utility` |
| 配置路径 | `ZEngine.Config` |
| 编辑器工具 | `ZEngine.Editor` |

---

