# ZEngine API 文档

> 状态：参考手册
> 更新：2026-12-04
> 版本：基于 2026-08-18 代码版本（`Assets/Plugins/ZEngine`）  
> 适用：开发者参考 / AI 代码生成查询  
> 项目：Unity 2022.3 LTS + HybridCLR + YooAsset  
> 变更：[2026-08-18] 依据源码全量重写——修正 UGUI/FGUI 打开 View 的签名、FSM 节点接口、本地化/存档/输入/HTTP 等模块的过时 API；新增场景管理、鼠标事件、A* 寻路、简易 Timeline、InputKeyControl、ReferenceCollector、工具类等章节<br>
> 变更：[2026-06-01] WebSocketChannel——新增文本（JSON）消息支持：`SendText` / `RegisterTextHandler` / `UnregisterTextHandler`；文本帧与二进制帧共享同一连接，主线程安全分发<br>
> 变更：[2026-05-29] 网络模块——修正 Send/RegisterHandler/UnregisterHandler 签名；修正 NetworkState / DisconnectReason 枚举值；新增 WebSocketChannel 完整属性表与使用示例；新增 NetworkChannelType 枚举说明<br>
> 变更：[2026-05-19] UGUI API 重构；AudioManager——新增位置音效 `SetSoundListener` / `PlaySoundAtPosition`<br>

---

## 目录

1. [架构概述](#架构概述)
2. [快速启动](#快速启动)
3. [核心 — ZEngineMain](#核心--zenglinemain)
4. [引用池 — ReferencePool](#引用池--referencepool)
5. [事件系统 — EventManager](#事件系统--eventmanager)
6. [日志系统 — LogManager](#日志系统--logmanager)
7. [计时器 — TimerManager](#计时器--timermanager)
8. [资源管理 — ResourceManager](#资源管理--resourcemanager)
9. [场景管理 — SceneManager](#场景管理--scenemanager)
10. [对象池 — ObjectPoolManager](#对象池--objectpoolmanager)
11. [网络 — NetworkManager](#网络--networkmanager)
12. [HTTP — HttpManager](#http--httpmanager)
13. [音频 — AudioManager](#音频--audiomanager)
14. [UI（UGUI）— UUIManager](#uiugui--uuimanager)
15. [UI（FGUI）— UIManager](#uifgui--uimanager)
16. [有限状态机 — FiniteStateMachine](#有限状态机--finitestatemachine)
17. [过程状态机 — ProcedureFsm](#过程状态机--procedurefsm)
18. [A* 寻路 — AStarPathFinding](#a-寻路--astarpathfinding)
19. [输入系统 — InputManager](#输入系统--inputmanager)
20. [鼠标事件 — MouseManager](#鼠标事件--mousemanager)
21. [2D 碰撞 — ColliderManager](#2d-碰撞--collidermanager)
22. [本地化 — LocalizationManager](#本地化--localizationmanager)
23. [存档 — ArchiveManager](#存档--archivemanager)
24. [简易时间轴 — Timeline](#简易时间轴--timeline)
25. [工具类](#工具类)
26. [编辑器工具](#编辑器工具)
27. [常见错误排查](#常见错误排查)
28. [模块依赖图](#模块依赖图)

---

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

## 核心 — ZEngineMain

**命名空间**：`ZEngine.Core`  
**类型**：静态类

### 方法

| 方法 | 说明 |
|------|------|
| `Initialize(MonoBehaviour behaviour)` | 初始化引擎，注入驱动 MonoBehaviour，必须最先调用；对宿主 GameObject 执行 DontDestroyOnLoad |
| `CreateManager<T>(int priority = 0)` | 创建无参 Manager（`T : class, IManager`） |
| `CreateManager<T>(object param, int priority = 0)` | 创建带参 Manager，`param` 传给 `OnInit` |
| `Update()` | 驱动所有 Manager 的 `OnUpdate`，放入 MonoBehaviour.Update/FixedUpdate |
| `DrawGUI()` | 驱动所有 Manager 的 `OnGUI` |
| `Destroy()` | 依次销毁所有 Manager 并清空，执行注册的销毁回调 |
| `Contains<T>()` | 查询 Manager 是否已创建 |
| `Contains(Type type)` | 按 Type 查询 Manager 是否已创建 |
| `StartCoroutine(IEnumerator)` / `StartCoroutine(string)` | 在驱动 MonoBehaviour 上开启协程 |
| `StopCoroutine(Coroutine)` / `StopCoroutine(string)` | 停止协程 |
| `StopAllCoroutines()` | 停止全部协程 |
| `RegisterDestroyAction(Action)` | 注册引擎销毁时的回调 |

**注意**
- `priority` 越大，`OnUpdate` 越早执行（降序），不允许负数
- 同一类型的 Manager 只能创建一次，重复创建抛 `Exception`
- `Initialize` 重复调用、传入 null 都会抛异常；初始化 1 秒后没有任何 Manager 会被判定为初始化失败
- `ManagerWrapper` 保存每个 Manager 及其优先级，供内部排序使用

---

## 引用池 — ReferencePool

**命名空间**：`ZEngine.Reference`  
**类型**：类（全部成员为静态访问）

对象复用池，避免 GC。任何实现 `IReference` 的类均可入池。

### IReference 接口

```csharp
public interface IReference
{
    void OnRelease(); // 归还到池时调用，用于重置状态
}
```

### ReferencePool 静态成员

| 成员 | 类型 | 说明 |
|------|------|------|
| `InitCapacity` | `int` | 每类引用的初始容量，默认 100 |
| `Count` | `int` | 已登记的类型数 |
| `Spawn<T>()` | `T` | 取出一个 T 实例（`T : class, IReference, new()`），不存在则创建 |
| `Spawn(Type type)` | `IReference` | 按 Type 取出实例（需强转） |
| `Release(IReference item)` | `void` | 将对象归还到池（内部调用 OnRelease） |
| `Release<T>(List<T> items)` | `void` | 批量归还整个 List |

### ReferenceCollector（每类引用对应的池）

| 成员 | 说明 |
|------|------|
| `ClassType` | 引用的类型 |
| `Count` | 内部缓冲池数量 |
| `SpawnCount` | 外部（尚未归还）引用数量 |
| `Spawn()` / `Release(IReference)` | 申请 / 回收（回收类型不匹配抛异常） |
| `Clear()` | 清空该引用池 |

### 示例

```csharp
// 定义可入池的消息类（IEventMessage 本身就继承 IReference）
public class DamageEvent : IEventMessage
{
    public int Damage;
    public void OnRelease() => Damage = 0;

    public static DamageEvent Create(int damage)
    {
        var e = ReferencePool.Spawn<DamageEvent>();
        e.Damage = damage;
        return e;
    }
}

// 发送（EventManager.SendMessage 执行完会自动归还）
EventManager.Instance.SendMessage(DamageEvent.Create(100));

// 手动归还
ReferencePool.Release(someRef);

// 批量归还
ReferencePool.Release(listOfEvents);
```

---

## 事件系统 — EventManager

**命名空间**：`ZEngine.Manager.Event`  
**依赖**：`LogManager`

### 接口说明

`IEventMessage` 继承自 `IReference`：

```csharp
public interface IEventMessage : IReference { }
```

因此所有事件类**必须**实现 `OnRelease()`，且推荐通过 `ReferencePool.Spawn<T>()` 创建。

### 方法

| 方法 | 说明 |
|------|------|
| `AddListener<T>(Action<IEventMessage> listener)` | 注册泛型事件监听（`T : IEventMessage`，去重后追加到尾部） |
| `AddListener(Type type, Action<IEventMessage> listener)` | 按 Type 注册监听 |
| `RemoveListener<T>(...)` / `RemoveListener(Type, ...)` | 移除监听 |
| `SendMessage(IEventMessage message)` | **当帧**广播事件（同步、按注册顺序执行，执行完自动 `ReferencePool.Release` 归还引用） |
| `DelayMessage(IEventMessage message, int delayFrame = 1)` | **延迟 N 帧**后广播，常用于子线程发起的"切到主线程再派发" |
| `ClearListener()` | 清空所有监听 |

### 定义事件消息

```csharp
public class PlayerDiedEvent : IEventMessage
{
    public string PlayerName;
    public void OnRelease() => PlayerName = null;

    public static PlayerDiedEvent Create(string name)
    {
        var e = ReferencePool.Spawn<PlayerDiedEvent>();
        e.PlayerName = name;
        return e;
    }
}
```

### 使用示例

```csharp
// 注册
EventManager.Instance.AddListener<PlayerDiedEvent>(OnPlayerDied);
// 注销（组件销毁时务必注销）
EventManager.Instance.RemoveListener<PlayerDiedEvent>(OnPlayerDied);

// 发送（当帧）
EventManager.Instance.SendMessage(PlayerDiedEvent.Create("Alice"));
// 发送（延迟1帧，适用于子线程发起的事件）
EventManager.Instance.DelayMessage(PlayerDiedEvent.Create("Bob"), delayFrame: 1);

private void OnPlayerDied(IEventMessage msg)
{
    var e = (PlayerDiedEvent)msg;
    Debug.Log($"{e.PlayerName} 死亡");
}
```

**注意**
- `SendMessage` 执行完毕后自动归还消息对象，之后不得再访问
- 遍历中移除监听是安全的（内部保存了 next 节点）
- 使用 `EventGroup` 可批量管理同一组件的监听，统一注销

### EventGroup（批量管理）

```csharp
var group = new EventGroup();
group.AddListener<PlayerDiedEvent>(OnPlayerDied);
group.AddListener<LevelUpEvent>(OnLevelUp);

group.RemoveAllListener(); // 一次性注销该组所有监听
```

> 重复添加同一个类型+监听时，EventGroup 会打 `Debug.LogWarning` 提示已存在。

---

## 日志系统 — LogManager

**命名空间**：`ZEngine.Manager.Log`  
**说明**：基于 BqLog 的持久化日志系统。`LogManager` 创建后自动通过 `ZEngineLog.SetCallback` 接管框架日志输出。

### 日志输出（六等级）

| 方法 | 等级 | 说明 |
|------|------|------|
| `LogManager.Instance.Verbose(string msg)` | VERBOSE | 最详细，仅调试用 |
| `LogManager.Instance.Debug(string msg)` | DEBUG | 调试信息 |
| `LogManager.Instance.Info(string msg)` | INFO | 一般信息 |
| `LogManager.Instance.Warning(string msg)` | WARNING | 警告 |
| `LogManager.Instance.Error(string msg)` | ERROR | 错误（同时触发紧急日志上传） |
| `LogManager.Instance.Fatal(string msg)` | FATAL | 致命错误（同时触发紧急日志上传） |

### 常用功能

| 方法 | 说明 |
|------|------|
| `TakeSnapShot(string snapshotName = "localtime")` | 抓取最近一段时间的日志快照（字符串），`snapshotName` 指定时间显示格式（如 `"localtime"`、`"UTC+8"`） |
| `Flush()` | 强制刷新日志缓冲区到磁盘 |
| `GetLog()` | 获取底层 `bq.log` 对象，使用 BqLog 特有功能 |
| `DecodeLogFileToString(path, privKey = "")` | 解码 BqLog 二进制日志文件为字符串（压缩日志需传私钥） |
| `DecodeLogFileToFile(srcPath, outPath, privKey = "")` | 解码日志文件并直接写入输出文件，返回是否成功 |

**日志上传**：`Error` / `Fatal` 时框架自动 `Flush` 并通过 `HttpManager.PostAsync` 把日志快照上传到 `_upLoadUrl`（`LogManager.cs` 中的常量，需自行配置服务器地址），Payload 结构见 `LogUploadPayLoad`。

**日志配置**：全局类 `LogConfig` 提供三个 Appender（Console / TextFile / CompressedFile）的开关与参数，默认开启文件与压缩日志输出。修改字段后重启生效。

**框架内部日志**：`ZEngineLog.Log / Warning / Error / Exception(string)`，自动路由到 LogManager；也可通过 `ZEngineLog.RegisterCallback` 追加自定义回调。

**依赖**：`Error`/`Fatal` 上传需要已创建 `HttpManager`。

---

## 计时器 — TimerManager

**命名空间**：`ZEngine.Manager.Timer`  
**依赖**：`LogManager`

### TimerManager 工厂方法

| 方法 | 说明 |
|------|------|
| `CreateOnceTimer(Action callback, float delay)` | 延迟 `delay` 秒后触发**一次** |
| `CreatePepeatTimer(Action callback, float delay, float interval)` | 延迟后，每隔 `interval` 秒永久触发（注意方法名是 `Pepeat`） |
| `CreatePepeatTimer(Action callback, float delay, float interval, float duration)` | 延迟后，在 `duration` 秒内每隔 `interval` 秒触发 |
| `CreatePepeatTimer(Action callback, float delay, float interval, long maxTriggerCount)` | 延迟后，每隔 `interval` 秒触发，共 `maxTriggerCount` 次 |
| `CreateDurationTimer(Action callback, float delay, float duration)` | 延迟后，在 `duration` 秒内**每帧**触发 |
| `CreateForeverTimer(Action callback, float delay)` | 延迟后，**每帧**永久触发 |
| `CreateTimer(Action callback, float delay, float interval = -1, float duration = -1, long maxTriggerCount = 1)` | 底层通用创建；负数表示"不限制" |

所有方法返回 `Timer` 实例（对象来自引用池，结束后自动归还）。

### Timer 实例成员

| 成员 | 说明 |
|------|------|
| `Kill()` | 静默取消计时器（**不触发回调**），已创建的计时器可随时取消 |
| `Pause()` | 暂停（不计时，不触发回调） |
| `Resume()` | 恢复 |
| `Reset()` | 重置所有计时状态（延迟/间隔/次数/结束标记） |
| `IsOver` | 是否已结束 |
| `IsPause` | 是否暂停中 |
| `DelayTime` | 配置的延迟时间 |
| `Remaining` | 延迟倒计时剩余时间 |
| `CallBack` | 回调函数引用 |

### 参数语义

| 参数 | 负数（-1）含义 | 正数含义 |
|------|-------------|---------|
| `interval` | 每帧触发 | 每隔 N 秒触发 |
| `duration` | 不限时长 | 超过该时长后停止（**超时那帧不触发回调**） |
| `maxTriggerCount` | 不限次数 | 累计触发 N 次后停止（**第 N 次仍触发回调**） |

> 注意 `CreateTimer` 的 `maxTriggerCount` 默认值是 `1`，即默认只触发一次；`CreateOnceTimer` 即其特例。

### 示例

```csharp
var tm = TimerManager.Instance;

// 3 秒后执行一次
tm.CreateOnceTimer(() => Debug.Log("3秒到"), 3f);

// 每 0.5 秒执行，共 5 次
tm.CreatePepeatTimer(() => Debug.Log("tick"), 0f, 0.5f, 5L);

// 每 1 秒执行，持续 10 秒
tm.CreatePepeatTimer(() => Debug.Log("tick"), 0f, 1f, 10f);

// 存引用，后续可取消
var t = tm.CreatePepeatTimer(() => Debug.Log("tick"), 0f, 1f);
t.Kill(); // 静默取消，不触发回调
```

---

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

## 对象池 — ObjectPoolManager

**命名空间**：`ZEngine.Manager.Pool`  
**依赖**：`ResourceManager`、`LogManager`  
**说明**：专用于 Unity GameObject 的对象池，资源加载是异步的。

### 创建参数 `CreateParameters`

| 字段 | 类型 | 默认值 | 说明 |
|------|------|--------|------|
| `EnableLazyPool` | bool | false | 是否启用惰性对象池 |
| `DefaultInitCapacity` | int | 0 | 池初始容量 |
| `DefaultMaxCapacity` | int | int.MaxValue | 池最大容量（必须 ≥ 初始容量） |
| `DefaultDestroyTime` | float | -1f | 静默销毁时间（秒），-1 表示不自动销毁 |

### ObjectPoolManager 方法

| 方法 | 说明 |
|------|------|
| `Spawn(string location, string tag = "", bool forceClone = false, params object[] userDatas)` | 取出（或创建）一个 GameObject，返回 `SpawnGameObject` |
| `CreatePool(string location, string tag = "", bool dontDestroy = false, int initCapacity = 0, int maxCapacity = int.MaxValue, float destroyTime = -1f)` | 预创建对象池，返回 `GameObjectCollector` |
| `IsHasPool(string location)` | 是否已存在该地址的对象池 |
| `GetSpawnGameObjectsByTag(string tag)` | 按标签获取所有正在使用的对象 |
| `DestroyAll()` | 销毁所有非 `DontDestroy` 对象池 |
| `IsAllDone()` | 所有对象池是否都已加载完毕 |

> 未预创建对象池时，第一次 `Spawn` 会异步加载资源并创建池（使用默认参数），可用 `IsHasPool` 提前判断。

### SpawnGameObject（取出的对象包装）

| 成员 | 说明 |
|------|------|
| `Go` | 取出的 GameObject（异步加载完成前可能为 null） |
| `UserData` / `UserDatas` | 用户自定义数据（`UserData` 为第一个） |
| `Completed` | 加载完成事件；若 `Go` 已就绪则订阅时**立即回调** |
| `Restore()` | 归还对象到池 |
| `Discard()` | 销毁该对象（不归还池） |
| `ESpawnState` | `None` / `Restore` / `Discard`（内部状态） |

### GameObjectCollector（对象池）

| 成员 | 说明 |
|------|------|
| `Location` / `Tag` / `DontDestroy` / `InitCapacity` / `MaxCapacity` / `DestroyTime` | 池配置 |
| `IsDone` / `States` | 资源是否加载完毕 / YooAsset 加载状态（`EOperationStatus`） |
| `CacheCount` / `SpawnCount` | 内部缓存数 / 外部使用数 |
| `Spawn(bool forceClone, params object[] userDatas)` | 取对象 |
| `GetSpawnGameObjects()` | 获取所有正在使用的对象 |
| `CanAutoDestroy()` | 静默时间内无使用是否可销毁 |
| `Destroy()` | 销毁对象池及其资源 |

### 示例

```csharp
// 异步取出（首次调用会加载资源）
var spawnObj = ObjectPoolManager.Instance.Spawn("Bullet");
spawnObj.Completed += (obj) =>
{
    obj.Go.transform.position = spawnPoint;
    obj.Go.SetActive(true);

    // 使用完毕后归还
    TimerManager.Instance.CreateOnceTimer(() => obj.Restore(), 3f);
};

// 预创建对象池 + 标签管理
var pool = ObjectPoolManager.Instance.CreatePool("Enemy", tag: "Enemy", dontDestroy: true, initCapacity: 5);
```

---

## 网络 — NetworkManager

**命名空间**：`ZEngine.Manager.Network`  
**协议支持**：TCP、UDP（LiteNetLib）、WebSocket（websocket-sharp）  
**说明**：NetworkManager 持有三个通道，所有消息基于 **Protobuf（`Google.Protobuf.IMessage`）**，连接状态变化通过 EventManager 派发事件。

### NetworkManager 属性与方法

| 成员 | 说明 |
|------|------|
| `TcpChannel` | TCP 通道实例 |
| `UdpChannel` | UDP 通道实例 |
| `WebSocketChannel` | WebSocket 通道实例 |
| `DisconnectAll()` | 断开所有通道连接 |

### 通道公共能力（NetworkChannelBase / INetworkChannel）

所有通道共有：`Name`、`ChannelType`、`State`、`IsConnected`、`Host`、`Port`，
以及 `Connect(host, port)`、`Disconnect()`、`Send(int messageId, IMessage message)`、`RegisterHandler<T>(int messageId, Action<T>)`、`UnregisterHandler(int messageId)`。

`RegisterHandler<T>` 中 `T : IMessage<T>, new()`，内部注册 `MessageParser`，性能优于反射。

### 网络事件（通过 EventManager 监听）

> **重要**：网络事件由 `EventManager.Instance.DelayMessage` 派发，即**下一帧**才送达监听者。所有事件都带 `ChannelName` 字段区分通道。

| 事件类 | 字段 |
|------|------|
| `NetworkConnectedEvent` | ChannelType / ChannelName / Host / Port |
| `NetworkDisconnectedEvent` | ChannelType / ChannelName / Reason |
| `NetworkConnectFailedEvent` | ChannelType / ChannelName / ErrorMessage |
| `NetworkErrorEvent` | ChannelType / ChannelName / ErrorMessage |
| `NetworkReconnectingEvent` | ChannelType / ChannelName / CurrentCount / MaxCount |
| `NetworkReconnectedEvent` | ChannelType / ChannelName / Host / Port |
| `NetworkReconnectFailedEvent` | ChannelType / ChannelName |

```csharp
EventManager.Instance.AddListener<NetworkConnectedEvent>(OnConnected);
EventManager.Instance.AddListener<NetworkDisconnectedEvent>(OnDisconnected);

private void OnConnected(IEventMessage msg)
{
    var e = (NetworkConnectedEvent)msg;
    Debug.Log($"[{e.ChannelName}] 已连接: {e.Host}:{e.Port}");
}

private void OnDisconnected(IEventMessage msg)
{
    var e = (NetworkDisconnectedEvent)msg;
    Debug.Log($"[{e.ChannelName}] 断开，原因: {e.Reason}");
}
```

### TcpChannel

可靠的游戏逻辑传输（登录、背包、战斗指令等），支持心跳检测与指数退避自动重连。

**消息格式**：`[Length(4字节)] + [MessageId(2字节)] + [Body(变长)]`，心跳 MessageId = `0`。

#### 属性

| 属性 | 类型 | 默认值 | 说明 |
|------|------|--------|------|
| `HeartbeatEnabled` | bool | true | 是否启用自动心跳 |
| `HeartbeatInterval` | float | 5f | 心跳发送间隔（秒） |
| `HeartbeatTimeout` | float | 15f | 单次心跳超时时间（秒） |
| `MaxHeartbeatTimeoutCount` | int | 3 | 累计超时达到该值后强制断开 |
| `AutoReconnectEnabled` | bool | true | 是否启用自动重连 |
| `ReconnectInterval` | float | 3f | 重连基础间隔（指数退避起点） |
| `MaxReconnectInterval` | float | 60f | 重连最大等待时间（指数退避上限） |
| `MaxReconnectCount` | int | 5 | 最大重连次数 |
| `IsReconnecting` | bool | — | 是否处于重连等待中 |

#### 使用示例

```csharp
var tcp = NetworkManager.Instance.TcpChannel;

tcp.HeartbeatInterval = 5f;
tcp.HeartbeatTimeout  = 15f;
tcp.MaxReconnectCount = 5;
tcp.ReconnectInterval = 3f;

tcp.Connect("127.0.0.1", 8888);
tcp.Send(1001, myLoginRequest);              // 发送 Protobuf 消息
tcp.RegisterHandler<LoginResponse>(1001, msg =>
{
    Debug.Log($"登录结果: {msg.Code}");
});
tcp.UnregisterHandler(1001);
tcp.SendHeartbeat();                          // 手动发心跳（一般无需）
tcp.Disconnect();
```

> 收到**任何**消息都会重置心跳计时；发送任意消息也会重置心跳发送计时。

### UdpChannel

实时性要求高的同步（移动、战斗、状态同步），基于 LiteNetLib。

**消息格式**：`[MessageId(2字节)] + [Body(变长)]`

#### 属性与方法

| 成员 | 说明 |
|------|------|
| `AutoReconnectEnabled` / `MaxReconnectCount` / `ReconnectInterval` | 自动重连配置（固定间隔，无指数退避） |
| `IsReconnecting` | 是否正在重连 |
| `SetConnectionKey(string key)` | 设置连接密钥（默认 `"ZEngine"`，需在 Connect 前设置） |
| `Send(int messageId, IMessage message)` | 发送（`ReliableOrdered` 可靠有序） |
| `Send(int messageId, IMessage message, DeliveryMethod deliveryMethod)` | 发送（指定 LiteNetLib 传输方式） |

```csharp
var udp = NetworkManager.Instance.UdpChannel;
udp.SetConnectionKey("my-key");
udp.Connect("127.0.0.1", 7777);

// 位置同步用不可靠传输
udp.Send(2001, new MoveMsg { X = 1, Y = 2 }, DeliveryMethod.Unreliable);
udp.Send(2002, new SkillMsg { Id = 3 });   // 默认 ReliableOrdered
```

### WebSocketChannel

实时推送、AI 对话、匹配等场景，底层 websocket-sharp，回调在后台线程触发、业务回调在主线程统一分发。

支持两种消息模式，可在同一连接上混用：

| 模式 | 帧类型 | 格式 | 适用场景 |
|------|--------|------|----------|
| **二进制（Protobuf）** | Binary | `[MessageId(2字节)] + [Body(变长)]` | 游戏逻辑、结构化数据 |
| **文本（JSON）** | Text | 任意 UTF-8 字符串 | AI 对话、灵活协议、Python/Node.js 后端 |

#### 属性

| 属性 | 类型 | 默认值 | 说明 |
|------|------|--------|------|
| `UseSsl` | bool | false | 是否使用 `wss://`（需在 `Connect(host, port)` 前设置） |
| `HeartbeatEnabled` | bool | true | 是否启用心跳 |
| `HeartbeatInterval` | float | 5f | 心跳发送间隔（秒） |
| `HeartbeatTimeout` | float | 15f | 超时未收到任何消息则断开（秒） |
| `HeartbeatMessageId` | int | 1 | 二进制心跳消息的 MessageId |
| `HeartbeatMessageFactory` | `Func<IMessage>` | null | 自定义二进制心跳消息工厂 |
| `HeartbeatTextFactory` | `Func<string>` | null | 自定义文本心跳工厂（JSON 心跳） |
| `AutoReconnectEnabled` | bool | true | 是否启用自动重连 |
| `ReconnectInterval` | float | 3f | 重连等待间隔（秒，固定） |
| `MaxReconnectCount` | int | 5 | 最大重连次数 |
| `IsReconnecting` | bool | — | 是否处于重连等待中 |

> 心跳优先级：`HeartbeatMessageFactory`（二进制）→ `HeartbeatTextFactory`（文本）→ WebSocket Ping 帧。三者均为 null 时退化为 Ping 帧。

#### 连接方式

```csharp
var ws = NetworkManager.Instance.WebSocketChannel;

// 方式一：host + port（按 UseSsl 自动拼 ws:// 或 wss:// 前缀）
ws.UseSsl = false;
ws.Connect("127.0.0.1", 9090);

// 方式二：完整 URL（推荐，支持带路径的端点）
ws.Connect("ws://127.0.0.1:9090/chat");
ws.Connect("wss://api.example.com/realtime");
```

#### 二进制消息（Protobuf）

```csharp
var ws = NetworkManager.Instance.WebSocketChannel;

// 配置（连接前设置）
ws.HeartbeatEnabled  = true;
ws.HeartbeatInterval = 10f;
ws.HeartbeatTimeout  = 30f;
// 使用 Protobuf 消息作为心跳（不设置则退化为 Ping 帧）
ws.HeartbeatMessageId      = 1;
ws.HeartbeatMessageFactory = () => new HeartbeatRequest { Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
ws.AutoReconnectEnabled = true;
ws.MaxReconnectCount    = 5;
ws.ReconnectInterval    = 3f;

ws.Connect("ws://127.0.0.1:9090/gateway");

ws.Send(2001, new ChatMessage { Text = "你好" });

ws.RegisterHandler<ChatMessage>(2001, msg => Debug.Log($"收到: {msg.Text}"));
ws.UnregisterHandler(2001);

ws.Disconnect();
```

#### 文本消息（JSON）

```csharp
var ws = NetworkManager.Instance.WebSocketChannel;

// 禁用内置心跳，由上层自行发送应用层心跳
ws.HeartbeatEnabled = false;
// 或使用文本心跳工厂
ws.HeartbeatTextFactory = () => "{\"type\":\"ping\",\"seq\":1}";

ws.AutoReconnectEnabled = true;
ws.MaxReconnectCount    = 10;

// 注册文本消息回调（主线程触发，线程安全；同一通道只支持一个文本处理器）
ws.RegisterTextHandler(text => Debug.Log($"收到 JSON: {text}"));

ws.Connect("ws://127.0.0.1:8080/leiya");
ws.SendText("{\"type\":\"chat\",\"msg\":\"hi\"}");

ws.UnregisterTextHandler();
ws.Disconnect();
```

#### 文本消息 API

| 方法 | 说明 |
|------|------|
| `SendText(string text)` | 发送 UTF-8 文本帧（异步，不阻塞主线程） |
| `RegisterTextHandler(Action<string> handler)` | 注册文本消息回调；每次调用覆盖前一个 |
| `UnregisterTextHandler()` | 注销文本消息回调 |

> **线程安全**：websocket-sharp 后台线程收到消息后入队，主线程 `Update()` 中出队并调用 handler，业务代码始终在主线程执行。连接状态事件也走同样的后台入队、主线程出队机制。

### 枚举

```csharp
enum NetworkChannelType { Tcp = 0, Udp = 1, WebSocket = 2 }

enum NetworkState { Disconnected = 0, Connecting = 1, Connected = 2, Disconnecting = 3 }

enum DisconnectReason
{
    Unknown = 0, Manual = 1, Timeout = 2,
    ServerClosed = 3, NetworkError = 4, Kicked = 5
}
```

---

## HTTP — HttpManager

**命名空间**：`ZEngine.Manager.Http`  
**依赖**：`LogManager`  
**底层**：`UnityWebRequest` + `UniTask`  
**默认**：Content-Type: application/json，超时 30 秒。

### 配置方法

| 方法 | 说明 |
|------|------|
| `SetBaseUrl(string url)` | 设置基础 URL，之后可使用相对路径 |
| `SetDefaultTimeout(int seconds)` | 设置默认超时时间 |
| `SetAuthorization(string token)` | 设置 Authorization 请求头 |
| `SetBearerToken(string token)` | 设置 `Bearer {token}` 格式认证头 |
| `ClearAuthorization()` | 清除认证头 |
| `SetHeader(string key, string value)` | 添加/修改默认请求头 |
| `RemoveHeader(string key)` | 移除默认请求头 |
| `ClearDefaultHeaders()` | 清空所有默认请求头 |

### 请求方法（均支持 `headers`、`timeout`、`cancellationToken` 可选参数）

| 方法 | 说明 |
|------|------|
| `GetAsync(url)` / `GetAsync<T>(url)` | GET，返回 `HttpResponse` / 自动反序列化 `HttpResponse<T>` |
| `PostAsync(url, object body = null)` / `PostAsync<T>(...)` | POST，body 自动序列化为 JSON |
| `PostJsonAsync(url, string jsonBody)` | POST 原始 JSON 字符串 |
| `PutAsync(url, body = null)` / `PutAsync<T>(...)` | PUT |
| `DeleteAsync(url)` / `DeleteAsync<T>(url)` | DELETE |
| `PostFormAsync(url, Dictionary<string,string> formData)` / `PostFormAsync<T>(...)` | 表单 POST |
| `DownloadAsync(url, IProgress<float> progress = null)` | 下载文件，返回 `HttpResponse`（字节在 `RawBytes`），支持进度回调 |
| `DownloadTextAsync(url)` | 下载文本，返回 `HttpResponse<string>` |

### HttpResponse 属性

| 属性 | 类型 | 说明 |
|------|------|------|
| `IsSuccess` | bool | 是否成功（`Result == HttpResult.Success`） |
| `StatusCode` | long | HTTP 状态码 |
| `Result` | `HttpResult` | 结果枚举 |
| `Error` | string | 错误信息 |
| `RawText` | string | 原始响应文本 |
| `RawBytes` | byte[] | 原始响应字节 |
| `Headers` | `Dictionary<string,string>` | 响应头 |
| `Data` | T（泛型版） | 反序列化后的数据 |

### HttpResult 枚举

```csharp
HttpResult.Success = 0       // 成功（2xx）
HttpResult.NetworkError = 1  // 网络连接错误
HttpResult.Timeout = 2       // 超时
HttpResult.ServerError = 3   // 服务器错误（5xx）
HttpResult.ClientError = 4   // 客户端错误（4xx）
HttpResult.ParseError = 5    // JSON 解析失败
HttpResult.Cancelled = 6     // 请求被取消（CancellationToken）
HttpResult.Unknown = 99      // 未知错误
```

### 示例

```csharp
var http = HttpManager.Instance;
http.SetBaseUrl("https://api.example.com");
http.SetBearerToken("my-jwt-token");

// GET + 反序列化
var response = await http.GetAsync<UserInfo>("/user/profile");
if (response.IsSuccess)
    Debug.Log(response.Data.Name);

// POST
var result = await http.PostAsync("/login", new { username = "admin", password = "123456" });

// 下载（带进度）
var progress = new Progress<float>(p => Debug.Log($"下载进度: {p:P0}"));
var file = await http.DownloadAsync("https://cdn.example.com/file.zip", progress: progress);
byte[] bytes = file.RawBytes;
```

---

## 音频 — AudioManager

**命名空间**：`ZEngine.Manager.Audio`  
**依赖**：`ResourceManager`、`LogManager`

### EAudioLayer 枚举

```csharp
EAudioLayer.Music    // 背景音乐（同时只播一个，切换时覆盖）
EAudioLayer.Ambient  // 环境音效
EAudioLayer.Voice    // 语音（同时只播一个）
EAudioLayer.Sound    // 音效（可多个同时播放，PlayOneShot）
```

### 播放方法

| 方法 | 说明 |
|------|------|
| `PlayMusic(string location, bool loop)` | 播放背景音乐 |
| `PlayMusic(AudioClip clip, bool loop)` | 直接用 AudioClip 播放背景音乐 |
| `PlayAmbient(string location, bool loop)` | 播放环境音效 |
| `PlayVoice(string location)` | 播放语音（静音时跳过） |
| `PlaySound(string location)` | 播放音效（全局，无距离衰减；静音时跳过） |
| `PlaySound(AudioSource audioSource, string location)` | 在指定 AudioSource 上播放音效（PlayOneShot，静音时跳过） |
| `PlaySoundAtPosition(string location, Vector3 worldPos, float minDistance = 5f, float maxDistance = 30f)` | 在世界坐标播放音效，音量按 XY 距离线性衰减（2D 适配） |
| `SetSoundListener(Transform listener)` | 注册距离衰减监听器（通常为主摄像机），传 `null` 退化为全音量 |
| `Stop(EAudioLayer layer)` | 停止指定层级的播放 |

### 音量与静音

| 方法 | 说明 |
|------|------|
| `Mute(bool isMute)` | 全部频道静音 |
| `Mute(EAudioLayer layer, bool isMute)` | 指定频道静音 |
| `IsMute(EAudioLayer layer)` | 查询指定频道是否静音 |
| `Volume(float volume)` | 设置全部频道音量（0~1，自动 Clamp） |
| `Volume(EAudioLayer layer, float volume)` | 设置指定频道音量 |
| `GetVolume(EAudioLayer layer)` | 获取指定频道当前音量 |

### 资源管理

| 方法 | 说明 |
|------|------|
| `Preload(string location, EAudioLayer layer)` | 预加载音频资源（同一资源被多人等待时会合并为一次加载） |
| `Release(EAudioLayer layer)` | 释放指定层级所有音频（Sound 层会同时停止全部位置音效） |
| `Release(EAudioLayer layer, string location)` | 释放指定层级的特定音频 |
| `ReleaseAll()` | 释放全部音频资源并销毁所有位置音效 |
| `GetAudioSource(EAudioLayer layer)` | 获取该层级的原始 AudioSource 组件 |

### 位置音效衰减规则

| 距离 | 音量 |
|------|------|
| ≤ `minDistance` | 全音量（Sound 层当前音量） |
| ≥ `maxDistance` | 0（静音） |
| 中间 | 线性插值 |

- 衰减基于 **XY 平面距离**（忽略 Z 轴），适配 2D 正交相机
- 未调用 `SetSoundListener` 时退化为全音量播放，不报错
- 位置音效播放完毕（或 clip 加载失败）由 OnUpdate 自动销毁

### 示例

```csharp
var audio = AudioManager.Instance;

audio.PlayMusic("BGM/MainTheme", loop: true);
audio.Volume(EAudioLayer.Music, 0.8f);
audio.PlaySound("SFX/ButtonClick");
audio.Mute(EAudioLayer.Sound, true);

// 位置音效（初始化时注册监听器）
audio.SetSoundListener(Camera.main.transform);

// NPC 脚步声：5 格内全音量，30 格外静音
audio.PlaySoundAtPosition("SFX/Footstep", npc.transform.position, minDistance: 5f, maxDistance: 30f);
```

---

## UI（UGUI）— UUIManager

**命名空间**：`ZEngine.Manager.UI.UGUI`（`UBaseView` 在 `ZEngine.Manager.UI`）  
**依赖**：`ObjectPoolManager`、`ResourceManager`

ZEngine UGUI 采用 **MVC 架构**：View（显示）+ Controller（逻辑）+ Model（数据）。View/Controller/Model 关闭时统一归还 `ReferencePool`。

### UIRoot 创建方式

`UUIManager.OnInit()` 自动在场景中创建 UIRoot（ScreenSpaceOverlay Canvas，1920×1080 参考分辨率、MatchWidthOrHeight=0.5）及 7 个层级容器，并自动创建 **EventSystem**（若场景中不存在）。**无需在场景中预先放置任何 UI 对象**。

### 层级 UUILayer 枚举

```csharp
UUILayer.Background_Layer = 1000  // 背景层
UUILayer.Bottom_Layer     = 2000  // 底层（默认）
UUILayer.Middle_Layer     = 3000  // 中层
UUILayer.Top_Layer        = 4000  // 顶层
UUILayer.Window_Layer     = 5000  // 弹窗层
UUILayer.Guide_Layer      = 6000  // 引导层
UUILayer.Max_Layer        = 7000  // 最外层
```

通过 `UUIManager.Instance.GetLayer(UUILayer)` 获取对应层级的父 GameObject。

### UIViewAttribute — 元数据特性（必须标注）

所有 View 类**必须**标注 `[UIViewAttribute]`。

```csharp
[UIViewAttribute(
    location:    "UI/MainPanel",           // 资源路径（必填）
    layer:       UUILayer.Bottom_Layer,    // 所属层级（默认 Bottom_Layer）
    isSingleton: true,                     // 是否单例（默认 true）
    isFullScreen: false)]                  // 是否全屏（全屏时自动隐藏下方 View）
public class MainPanelView : UBaseView { ... }
```

`LayerType`、`IsSingleton`、`IsFullScreen` 由框架从 Attribute 初始化，**不要在子类中 override**。

### UBaseView 子节点缓存

框架在调用 `Initialize()` **之前**自动遍历 Prefab 的完整子层级，将每个节点的 `Component[]` 缓存到内部字典（key = 相对根节点的路径）。子类直接通过路径访问，无需 Inspector 拖拽赋值。

| 方法 | 说明 |
|------|------|
| `GetChild<T>(string relativePath)` | 按相对路径取子节点上第一个 T 类型组件（`T : Component`），找不到返回 null |
| `GetChildGO(string relativePath)` | 按相对路径取子节点的 GameObject，找不到返回 null |

路径格式与 `Transform.Find` 相同，如 `"Header/NameText"`。同层级存在同名子节点时，缓存只保留 Transform 顺序靠前的那个。

### View 定义规范

```csharp
using ZEngine.Manager.UI;
using ZEngine.Manager.UI.UGUI;
using UnityEngine.UI;

[UIView("UI/CharacterPanel", UUILayer.Window_Layer, isSingleton: true, isFullScreen: false)]
public class CharacterPanelView : UBaseView
{
    public override Type ControllerType => typeof(CharacterPanelController);
    public override Type ModelType      => typeof(CharacterPanelModel);

    public Text   NameText;
    public Button CloseBtn;

    public override void Initialize()
    {
        // 子节点缓存已在 Initialize 前就绪
        NameText = GetChild<Text>("Header/NameText");
        CloseBtn = GetChild<Button>("Footer/CloseBtn");
    }

    public override void OnComplete() { }

    public override void OnRelease()
    {
        _eventGroup.RemoveAllListener();
        base.OnRelease(); // 框架自动：异步路径归还对象池 / 同步路径 Destroy
    }
}
```

> `UBaseView` 常用成员：`ID`（GUID，同类型多实例时区分）、`Data`（数据模型）、`OnDataChanged`、`CanRemoved`（置 true 后下帧自动关闭）、`_eventGroup`（受保护事件组，OnRelease 自动注销）。

### Controller 定义规范

```csharp
public class CharacterPanelController : UBaseController
{
    // _view / _model 由基类 SetView() 赋值
    public override void Initialize()
    {
        var view  = _view  as CharacterPanelView;
        var model = _model as CharacterPanelModel;

        view.NameText.text = model.CharName;
        view.CloseBtn.onClick.AddListener(
            () => UUIManager.Instance.CloseView<CharacterPanelView>());
    }

    public override void OnUpdate() { /* 每帧逻辑（仅 Visible 时调用） */ }

    public override void OnRelease()
    {
        var view = _view as CharacterPanelView;
        view?.CloseBtn.onClick.RemoveAllListeners();
        base.OnRelease(); // 必须调用，清空 _view / _model
    }
}
```

### Model 定义规范

```csharp
public class CharacterPanelModel : UBaseModel
{
    public string CharName = "周巧娘";
    public int    Level    = 10;

    public override void Initialize() { }
    public override void OnRelease()
    {
        CharName = null;
        Level    = 0;
    }
}
```

### UUIManager 方法

| 方法 | 说明 |
|------|------|
| `OpenViewSync<T>(UBaseModel model = null, Action<UBaseView> onViewOpened = null)` | **同步**打开 View（直接 Instantiate，不走对象池），返回 View 实例 |
| `OpenViewAsync<T>(UBaseModel model = null, Action<UBaseView> onViewOpened = null)` | **异步**打开 View（走对象池，**回调式**，返回 void） |
| `CloseView<T>(Action onViewClosed = null)` | 按类型关闭 View（关闭最顶层的一个） |
| `CloseView(string viewID, Action onViewClosed = null)` | 按 ID 精确关闭 View |
| `CloseAll()` | 关闭并归还所有 View |
| `HasView<T>()` | 该类型 View 是否已打开 |
| `GetLayer(UUILayer layer)` | 获取对应层级的父 GameObject |

**注意**
- **`OpenViewAsync` 是 void + `onViewOpened` 回调模式**，不是 `async UniTask<T>`，不能直接 `await`；在回调里取 `view`，加载失败时回调参数为 `null`
- 单例检查在资源加载前后各做一次；已存在时直接置顶（`BringToFront`）并回调，不重复加载
- 异步路径打开成功后 `view.PoolHandle = spawn`，关闭时自动 `Restore()` 归还对象池；同步路径关闭时 `Destroy`
- 全屏 View 打开/关闭时，框架自动刷新其下所有 View 的可见性
- `CanRemoved` 每次打开都会被重置为 `false`，对象池复用时无需手动清除
- Controller/Model 通过 `ReferencePool.Spawn(view.ControllerType / ModelType)` 创建，关闭时归还引用池

### 使用示例

```csharp
// ── 同步打开 ───────────────────────────────────────────────────
var view = UUIManager.Instance.OpenViewSync<CharacterPanelView>();

// ── 异步打开（回调模式）────────────────────────────────────────
UUIManager.Instance.OpenViewAsync<CharacterPanelView>((view) =>
{
    if (view == null) { Debug.LogError("加载失败"); return; }
    (view as CharacterPanelView).Refresh();
});

// ── 异步打开（携带 Model）──────────────────────────────────────
var model = ReferencePool.Spawn<CharacterPanelModel>();
model.CharName = "李大牛";
UUIManager.Instance.OpenViewAsync<CharacterPanelView>(model, view => { });

// ── 关闭 ──────────────────────────────────────────────────────
UUIManager.Instance.CloseView<CharacterPanelView>();   // 按类型
UUIManager.Instance.CloseView(panel.ID);               // 按 ID

// ── 查询 ──────────────────────────────────────────────────────
bool isOpen = UUIManager.Instance.HasView<CharacterPanelView>();

// ── 非单例多实例（NPC 头顶标签，自管理生命周期）────────────────
[UIView("UI/World/NPCNameTag", UUILayer.Window_Layer, isSingleton: false)]
public class NPCNameTag : UBaseView
{
    void Update()
    {
        if (npc.IsDead) CanRemoved = true; // 下帧自动关闭并归还对象池
    }
}
```

### 快速入门：完整面板步骤

```
1. 定义 Model      → 继承 UBaseModel，填充数据字段
2. 定义 View       → 继承 UBaseView，标注 [UIViewAttribute]
                     Initialize() 中用 GetChild<T>("路径") 取子节点组件
3. 定义 Controller → 继承 UBaseController，Initialize() 中刷新 UI / 绑定按钮
4. 制作 Prefab     → View 组件挂到 Prefab 根节点，子节点命名与路径一致
5. 调用            → UUIManager.Instance.OpenViewSync<T>() / OpenViewAsync<T>()
```

---

## UI（FGUI）— UIManager

**命名空间**：`ZEngine.Manager.UI`  
**依赖**：`LogManager`、`ResourceManager`  
**说明**：基于 FairyGUI 的 UI 管理，架构同 UGUI（MVC），基类为 `BaseView`、`BaseController`、`BaseModel`。View/Controller/Model 均通过 `ReferencePool` 管理。初始化时设置 1920×1080 等比缩放，`StageCamera` depth = 100（保证显示在 UGUI 之上）。

### EUILayer 枚举（7 层）

```csharp
EUILayer.Background_Layer = 1000  // 背景层
EUILayer.Bottom_Layer     = 2000  // 底层（默认）
EUILayer.Middle_Layer     = 3000  // 中层
EUILayer.Top_Layer        = 4000  // 上层
EUILayer.Window_Layer     = 5000  // 弹窗层
EUILayer.Guide_Layer      = 6000  // 引导层
EUILayer.Max_Layer        = 7000  // 最外层
```

### UIManager 方法

| 方法 | 说明 |
|------|------|
| `OpenViewSync<T>(BaseModel model = null, Action<BaseView> onViewOpend = null)` | **同步**打开 View（`T : BaseView, new()`），返回 View 实例 |
| `OpenViewAsync<T>(BaseModel model = null, Action<BaseView> onViewOpend = null)` | **异步**打开 View，返回 `async UniTask<T>`，可直接 `await` |
| `CloseView<T>(string viewID = "", Action onViewClosed = null)` | 按类型（或指定 ID）关闭 View，未传 ID 时关闭该类型最后打开的一个 |
| `CloseView(string viewID = "", Action onViewClosed = null)` | 按 ID 精确关闭 |
| `CloseAll()` | 关闭所有 View（同时归还 Controller/Data/View 引用） |
| `GetView<T>()` | 获取已打开的 View 实例，未打开返回 null |
| `CloseViewByLayer(EUILayer layer, Action onViewClosed = null)` | 关闭指定层级的所有 View |
| `GetLayer(EUILayer layer)` | 获取对应层级的父容器（`GComponent`） |
| `GetLayerOrder(BaseView view)` | 获取 View 在当前层级的 index |

**注意**
- `OpenViewSync` / `OpenViewAsync` 打开前都会**先关闭弹窗层（Window_Layer）所有 UI**
- 同步打开时若单例已存在：归还新建 View，重新赋值 Model，置顶后返回已存在实例
- 异步打开时若单例已存在：仅置顶并返回已存在实例（不重新赋值 Model）
- View 基类 `BaseView` 的 `LayerType` / `IsSingleton` / `ModelType` / `ControllerType` 是 `virtual` 属性，可覆盖（如 `public override EUILayer LayerType => EUILayer.Window_Layer;`）
- `BaseView` 不是 MonoBehaviour，资源（自身 `_fui.bytes` 及依赖包）通过 YooAsset 加载，`OnRelease` 中自动释放句柄、卸载组件

### View 定义规范

```csharp
public class MainView : BaseView
{
    public override EUILayer LayerType => EUILayer.Bottom_Layer;

    public override void Initialize()
    {
        // 初始化包名/组件名等（例：_pkgName = "Main"; _resName = "MainView";）
    }

    public override void OnComplete()
    {
        // View 加载完成后调用（_view 已可用）
    }

    public override void OnRelease()
    {
        base.OnRelease(); // 释放资源、注销事件
    }
}
```

### Controller / Model 定义规范

```csharp
public class MainController : BaseController
{
    public override void Initialize()
    {
        var view  = _view  as MainView;
        var model = _model as MainModel;
        // 绑定组件 / 事件
    }
    public override void OnUpdate() { }
    public override void OnRelease() { base.OnRelease(); }
}

public class MainModel : BaseModel
{
    public string Title;
    public override void Initialize() { Title = "默认标题"; }
    public override void OnRelease() { Title = null; }
}
```

### 使用示例

```csharp
// 异步打开（await）
var view = await UIManager.Instance.OpenViewAsync<MainView>();

// 同步打开（带 Model）
var model = ReferencePool.Spawn<MainModel>();
model.Title = "我的小镇";
UIManager.Instance.OpenViewSync<MainView>(model);

// 关闭
UIManager.Instance.CloseView<MainView>();
UIManager.Instance.CloseView(view.ID);
UIManager.Instance.CloseViewByLayer(EUILayer.Window_Layer);
```

### BaseView 布局辅助

| 方法 | 说明 |
|------|------|
| `SetToCorner(ScreenCorner corner, float marginX, float marginY)` | 对齐到屏幕四角（TopLeft/TopRight/BottomLeft/BottomRight） |
| `SetToCenter()` | 屏幕中心 |
| `SetToEdgeCenter(ScreenEdge edge, float offset = 0f)` | 对齐到屏幕四边中间（TopCenter/BottomCenter/LeftCenter/RightCenter） |
| `GetPosition(ScreenCorner corner, float marginX, float marginY)` | 计算角落位置 |

---

## 有限状态机 — FiniteStateMachine

**命名空间**：`ZEngine.AI.FSM`  
**说明**：支持主状态转换 + 并行状态节点，适合 AI Agent。

### 定义状态节点

```csharp
public class IdleState : IFsmNode
{
    public string Name => "IdleState";
    public FiniteStateMachine SubFsm => null; // 复合节点才有子 FSM

    public void OnEnter() { }
    public void OnUpdate() { }
    public void OnFixedUpdate() { }
    public void OnExit() { }
    public bool OnHandleMessage(object msg) => false;
}
```

> **注意**：`IFsmNode` 的接口方法均**不带参数**（旧版带 `FiniteStateMachine fsm` 参数，已废弃）。节点通过 `SubFsm` 属性访问子状态机。

### FiniteStateMachine 方法

| 方法 | 说明 |
|------|------|
| `Run(string entryNode)` | 启动 FSM，进入指定主状态（自动递归启动子 FSM） |
| `RunFirst()` | 启动 FSM，进入第一个节点 |
| `Transition(string nodeName)` | 切换主状态（触发当前状态 OnExit，新状态 OnEnter）；设置了 `Graph` 时会先校验转换关系 |
| `RevertToPreviousNode()` | 返回上一个节点 |
| `Update()` / `FixedUpdate()` | 驱动主状态 + 子 FSM + 所有并行状态 |
| `HandleMessage(object msg)` | 向主状态 + 子 FSM + 所有并行状态分发消息 |
| `Stop()` | 停止 FSM（先退出所有并行状态，再退出主状态） |
| `AddNode(IFsmNode node)` | 添加节点（重复添加警告） |
| `AddParallelNode(IFsmNode node)` | 添加并行状态（立即 OnEnter，不参与状态转换） |
| `RemoveParallelNode(string name)` | 移除并行状态（触发 OnExit） |
| `HasParallelNode(string name)` | 查询并行状态是否存在 |
| `CurrentNodeName` / `PreviousNodeName` | 当前 / 上一个节点名称 |
| `Graph` | `FsmGraph` 转换关系图（null 则不校验） |

### FsmGraph（转换关系图）

```csharp
var graph = new FsmGraph(globalNode: "AnyState"); // globalNode 可无条件转换到该节点
graph.AddTransition("IdleState", new List<string> { "WalkState", "TalkState" });
graph.AddTransition("WalkState", new List<string> { "IdleState" });

fsm.Graph = graph;
// Transition 时会校验："IdleState" 不能直接转到 "CombatState"（除非它是 globalNode）
```

### 示例（AI 小镇 Agent）

```csharp
var fsm = new FiniteStateMachine();
fsm.AddNode(new IdleState());
fsm.AddNode(new WalkState());
fsm.AddNode(new TalkState());

// 启动
fsm.Run("IdleState");

// 并行状态（LLM 思考、情绪系统同时运行）
fsm.AddParallelNode(new ThinkingNode());
fsm.AddParallelNode(new EmotionNode());

// 主状态切换（并行状态不受影响）
fsm.Transition("WalkState");

// 每帧驱动
fsm.Update();

// 停止（所有状态触发 OnExit）
fsm.Stop();
```

### FsmCompositeNode（复合状态，含子 FSM）

```csharp
// 复合节点通过构造函数传入名称，并设置 InitName 指定子 FSM 入口
public class CombatState : FsmCompositeNode
{
    public CombatState() : base("CombatState")
    {
        InitName = "AttackState"; // 进入该复合节点时子 FSM 启动的节点
    }
}
```

> `FsmCompositeNode` 的 `Name` 由构造参数决定（不能再 override），`InitName` 指定子 FSM 入口；进入时自动 `RunFirst()` / 按 `InitName` 启动子 FSM。

---

## 过程状态机 — ProcedureFsm

**命名空间**：`ZEngine.AI.FSM`  
**说明**：线性流程控制，适合游戏启动流程、关卡过场。

### 方法

| 方法 | 说明 |
|------|------|
| `AddNode(IFsmNode node)` | 添加流程节点（按添加顺序排列） |
| `Run()` | 启动，**从第一个节点开始**（无参数） |
| `Update()` / `FixedUpdate()` | 驱动当前节点 |
| `Switch(string nodeName)` | 切换到指定节点 |
| `SwitchNext()` | 切换到下一个节点（已是末尾则警告） |
| `SwitchLast()` | 切换到上一个节点（已是开头则警告） |
| `Stop()` | 停止 |
| `Current` / `Previous` | 当前 / 上一个节点名称（string） |

### 示例（启动流程）

```csharp
var procedure = new ProcedureFsm();
procedure.AddNode(new InitProcedure());
procedure.AddNode(new UpdateProcedure());
procedure.AddNode(new LoginProcedure());
procedure.AddNode(new MainMenuProcedure());

procedure.Run(); // 从 InitProcedure 开始

// 流程内部调用
procedure.SwitchNext(); // InitProcedure → UpdateProcedure
```

---

## A* 寻路 — AStarPathFinding

**命名空间**：`MotionFramework.AI`（注意不是 `ZEngine` 命名空间）

纯托管实现的 A* 寻路（二叉最小堆 + 懒惰删除）。**非线程安全**，仅在 Unity 主线程调用。

### 核心类型

```csharp
// 节点：继承后提供世界坐标与阻挡判断
public abstract class AStarNode
{
    public abstract Vector3 Position { get; }   // 世界位置，用于启发式距离
    public abstract bool IsBlock();             // 是否阻挡
    public void ClearTemper();                  // 清理临时数据（路径结束后）
}

// 图：提供邻居、移动代价、启发式
public interface IAStarGraph
{
    IEnumerable<AStarNode> Neighbors(AStarNode node);
    float MoveCost(AStarNode from, AStarNode to);   // 实际移动代价（可含地形权重）
    float Heuristic(AStarNode from, AStarNode to);  // 启发式（必须满足可接受性）
}
```

### 寻路接口

```csharp
public static List<AStarNode> FindPath(IAStarGraph graph, AStarNode from, AStarNode to)
```

**返回值约定**：
- 返回路径节点列表，**不含 from，含 to**
- `from == to` 时返回空列表
- 无可达路径（或 from 是阻挡节点）时返回 **null**

### 辅助工具

```csharp
// 方向模板
AStarPatterns.FourDirections     // 2D 四方向
AStarPatterns.EightDirections    // 2D 八方向
AStarPatterns.DiagonalDirections // 2D 对角方向

// 启发式距离（均基于 XY 平面）
AStarHeuristic.ManhattanDist(a, b)   // 曼哈顿，适合四方向
AStarHeuristic.ChebyshevDist(a, b)   // 切比雪夫，适合八方向
AStarHeuristic.OctileDist(a, b)      // Octile，八方向更精确
AStarHeuristic.EuclideanDist(a, b)   // 欧式，任意方向
```

### 示例（网格寻路）

```csharp
public class MyGridNode : AStarNode
{
    public Vector2Int Cell;
    public bool Blocked;
    public override Vector3 Position => new Vector3(Cell.x, Cell.y, 0);
    public override bool IsBlock() => Blocked;
}

public class MyGrid : IAStarGraph
{
    public IEnumerable<AStarNode> Neighbors(AStarNode node) { /* 返回四/八方向非阻挡邻居 */ }
    public float MoveCost(AStarNode from, AStarNode to) => 1f;
    public float Heuristic(AStarNode from, AStarNode to) =>
        AStarHeuristic.OctileDist(from.Position, to.Position);
}

var path = AStarPathFinding.FindPath(grid, fromNode, toNode);
if (path != null) { /* 沿 path 移动（不含起点） */ }
```

---

## 输入系统 — InputManager

**命名空间**：`ZEngine.Module.Input`  
**类型**：类（成员均为静态）  
**底层**：Unity Input System

### InputManager 属性

| 属性 | 类型 | 说明 |
|------|------|------|
| `AllGamepads` / `AllKeyboards` / `AllMouses` / `AllPointers` | `List<Gamepad>` 等 | 已连接设备列表（首次访问时刷新） |
| `MousePosition` | `Vector2` | 当前鼠标位置（屏幕坐标） |
| `GetCurrentDeviceType()` | `InputDeviceType` | 当前输入设备类型（Keyboard/Gamepad/Pointer） |

```csharp
enum InputDeviceType { None, Gamepad, Keyboard, Mouse, Pointer }
```

### InputManager 方法

| 方法 | 说明 |
|------|------|
| `GetKeyDown(Key key)` / `GetKey(Key)` / `GetKeyUp(Key)` | 键盘按下/按住/抬起（遍历所有键盘） |
| `GetKeyDown(GamepadButton)` / `GetKey(GamepadButton)` / `GetKeyUp(GamepadButton)` | 手柄按键 |
| `GetKeyDown(MouseButton)` / `GetKey(MouseButton)` / `GetKeyUp(MouseButton)` | 鼠标按键 |
| `GetKeyDown/GetKey/GetKeyUp(key, keyboard)` 等 | 指定设备的重载 |
| `AnyKeyDown()` / `AnyKeyUp()` | 任意按键按下/抬起 |
| `AnyKeyDown(out ButtonControl, out InputDeviceType)` / `AnyKeyUp(out ...)` | 同时输出按下的控件与设备类型 |
| `GetStickValue(GamepadButton stick)` / `GetStickValue(GamepadButton, Gamepad)` | 获取摇杆值（`GamepadButton.LeftStick` / `RightStick`，含死区归一化） |
| `GamepadVibrate(float low, float high, float time)` | 手柄震动（0~1，指定时长后自动停止） |
| `GamepadVibrate(Gamepad, float low, float high, float time)` | 指定手柄震动 |
| `GamepadStopVibrate()` / `GamepadStopVibrate(Gamepad)` | 停止手柄震动 |
| `GetInputControl(Key)` / `GetInputControl(GamepadButton)` / `GetInputControl(MouseButton)` | 获取对应 InputControl |

### MouseButton 枚举

```csharp
MouseButton.None, LeftButton, MiddleButton, RightButton,
MouseButton.ForwardButton, BackButton, Scroll, ClickCount
```

### 示例

```csharp
if (InputManager.GetKeyDown(Key.Space)) Jump();
if (InputManager.GetKey(Key.W))        MoveForward();
if (InputManager.GetKeyDown(MouseButton.LeftButton)) Fire();

Vector2 stick = InputManager.GetStickValue(GamepadButton.LeftStick);

// 手柄震动 0.5 秒
InputManager.GamepadVibrate(0.5f, 0.8f, 0.5f);

// 任意键按下（含设备类型）
if (InputManager.AnyKeyDown(out var control, out var deviceType))
    Debug.Log($"{deviceType} 按下了 {control.name}");
```

### InputKeyControl（可配置按键，支持持久化）

用于键位设置界面。一个绑定可同时支持键盘 / 鼠标 / 手柄，修改后通过 `PlayerPrefs` 持久化，`Reset()` 还原默认。

```csharp
// 构造：默认键盘按键
var jump = new InputKeyControl("Jump", Key.Space);
// 或默认鼠标按键
var attack = new InputKeyControl("Attack", MouseButton.LeftButton);
// 或键盘 + 手柄
var move = new InputKeyControl("Move", Key.W, GamepadButton.LeftStick);

// 属性（赋值即保存到 PlayerPrefs）
jump.Key          = Key.Space;
jump.MouseButton  = MouseButton.LeftButton;
jump.GamepadButton = GamepadButton.A;
jump.EnableGamepad // 是否启用手柄绑定（只读）

// 判断
jump.GetKeyDown(); jump.GetKey(); jump.GetKeyUp();
// 按键显示名（用于设置界面，自动区分 Switch 手柄 A/B 键）
string display = jump.GetDisplayName(InputManager.GetCurrentDeviceType());
// 指定输入设备
jump.SetInputDevice(Gamepad.current);
jump.IsCanControl(InputDeviceType.Gamepad);
jump.Reset(); // 还原默认绑定
```

### GamepadExtensions

```csharp
// 根据按钮控件反查 GamepadButton
GamepadButton b = gamepad.GetGamepadButton(someButtonControl);
```

---

## 鼠标事件 — MouseManager

**命名空间**：`ZEngine.Manager.Mouse`  
**依赖**：`LogManager`  
**说明**：基于旧版 `Input` 的高层鼠标事件（单击/双击/滚轮/拖拽），双击判定 0.25s、拖拽阈值 5 像素。

### 方法（Add 与 Remove 一一对应）

| 事件 | 回调参数 |
|------|---------|
| `AddLeftClickEvent` / `RemoveLeftClickEvent` | `Action<Vector2>`（屏幕坐标） |
| `AddLeftDoubleClickEvent` | `Action<Vector2>` |
| `AddRightClickEvent` | `Action<Vector2>` |
| `AddRightDoubleClickEvent` | `Action<Vector2>` |
| `AddScrollEvent` | `Action<MouseScrollEventArgs>` |
| `AddLeftDragBeginEvent` | `Action<Vector2>`（拖拽起点） |
| `AddLeftDraggingEvent` | `Action<MouseDragEventArgs>` |
| `AddLeftDragEndEvent` | `Action<MouseDragEventArgs>` |

### 事件数据类

```csharp
public class MouseDragEventArgs
{
    public Vector2 StartPosition;    // 拖拽起始屏幕坐标
    public Vector2 CurrentPosition;  // 当前帧屏幕坐标
    public Vector2 PreviousPosition; // 上一帧屏幕坐标
    public Vector2 Delta       => CurrentPosition - PreviousPosition; // 本帧位移
    public Vector2 TotalDelta  => CurrentPosition - StartPosition;    // 距起点总位移
}

public class MouseScrollEventArgs
{
    public float ScrollDelta; // 滚动量（正值向上，负值向下）
}
```

### 示例

```csharp
var mouse = MouseManager.Instance;

mouse.AddLeftClickEvent(pos => Debug.Log($"左键单击: {pos}"));
mouse.AddLeftDraggingEvent(args => Debug.Log($"拖拽中，delta: {args.Delta}"));
mouse.AddScrollEvent(args => CameraZoom(args.ScrollDelta));

// 不需要时移除（或组件销毁时）
mouse.RemoveLeftClickEvent(handler);
```

---

## 2D 碰撞 — ColliderManager

**命名空间**：`ZEngine.Module.Collider2D`  
**依赖**：`LogManager`  
**说明**：纯代码实现的 2D 碰撞系统（非 Unity PhysX），基于空间网格（20 格）加速，支持 Line / Box / Circle / Sector / Polygon / Chain 六种碰撞体。

### 碰撞体组件（挂载到 GameObject）

| 组件 | 说明 |
|------|------|
| `LineCollider2D` | 线段碰撞体 |
| `BoxCollider2D` | 矩形碰撞体 |
| `CircleCollider2D` | 圆形碰撞体 |
| `SectorCollider2D` | 扇形碰撞体（视野检测） |
| `PolygonCollider2D` | 多边形碰撞体 |
| `ChainCollider2D` | 链式线段碰撞体 |

`OnEnable` 自动注册到 `ColliderManager`，`OnDisable` 自动注销，无需手动管理。

### BaseCollider2D 公共成员

| 成员 | 类型 | 说明 |
|------|------|------|
| `Tag` | `ColliderTag` | 碰撞体标签（None/Player/Enemy/Floor） |
| `Position` | `Vector2` | 碰撞体中心世界坐标 |
| `GizmoColor` | `Color` | Gizmos 绘制颜色（命中时自动变红，退出恢复绿色，调试用） |
| `OnTriggerEnter` / `OnTriggerStay` / `OnTriggerExit` | `Action<BaseCollider2D>` | 开始重叠 / 持续重叠（每帧）/ 结束重叠 |

**碰撞过滤矩阵**（`ColliderManager` 内置，可按需修改）：Player 与 Player/Enemy/Floor 可碰撞，Enemy 与 Player/Enemy/Floor 可碰撞，Floor 与 Player/Enemy 可碰撞。

### 静态工具 CollisionUtils

覆盖各类型之间的相交判断，命名统一为 `AIntersectsB`：

```csharp
// 线段 × 各类
bool hit = CollisionUtils.LineIntersectsBox(lineData, boxData);
// 矩形 × 圆
bool hit = CollisionUtils.BoxIntersectsCircle(boxData, circleData);
// 圆 × 圆
bool hit = CollisionUtils.CircleIntersectsCircle(c1, c2);
// 扇形 × 多边形（视野）
bool hit = CollisionUtils.SectorIntersectsPolygon(sectorData, polygonData);
// 通用两碰撞体检测
bool hit = CollisionUtils.CheckCollision(ICollider2D a, ICollider2D b);
```

**射线检测**（可选 Tag 过滤）：

```csharp
bool hit = CollisionUtils.Raycast(origin, direction, maxDistance, out RaycastHitInfo2D hitInfo);
// 指定 Tag 过滤
int count = CollisionUtils.RaycastAll(origin, direction, maxDistance, ColliderTag.Enemy, out var hits);

public struct RaycastHitInfo2D
{
    public Vector2 Point;          // 命中点
    public Vector2 Normal;         // 法线
    public float Distance;         // 距离
    public ICollider2D Collider;   // 命中的碰撞体
}
```

### 示例

```csharp
var circle = gameObject.AddComponent<CircleCollider2D>();
circle.Tag = ColliderTag.Player;
circle.OnTriggerEnter += (other) =>
{
    if (other.Tag == ColliderTag.Enemy)
        Debug.Log("接触到敌人！");
};
```

---

## 本地化 — LocalizationManager

**命名空间**：`ZEngine.Manager.Localization`  
**依赖**：`LogManager`、`ResourceManager`、`EventManager`

### Language 枚举

```csharp
public enum Language { zh, en }  // 目前仅简体中文与英文
```

### 配置数据源

本地化文本/字体**不是框架内置表**，需要先注册取数委托：

```csharp
LocalizationManager.Instance.SetLocalizationData(
    textFunc: (fieldName, language) => MyConfig.GetText(fieldName, language), // (字段名, 语言) → 文本
    fontFunc: language => $"Fonts/{language}"                                  // 语言 → 字体资源路径
);
```

### 方法

| 方法 | 说明 |
|------|------|
| `ChangeLanguage(Language language)` | 切换语言，广播 `LocalizationMsg` 事件，已绑定的文本组件自动刷新 |
| `GetCurrentLanguage()` | 当前语言（字符串） |
| `GetAllLanguages()` | 全部语言种类（`string[]`） |
| `GetText(string fieldName)` | 获取本地化文本；未注册委托/取不到时返回 `[Missing Text: xxx]` 并告警 |
| `GetFontPath()` | 获取当前语言字体资源路径 |
| `GetAssetPath(string assetName)` | 获取本地化资源路径（图片等） |

### LocalizationTextBind 组件

挂载在 Text / TextMeshProUGUI 组件同一 GameObject 上，Inspector 设置 `fieldName` 后自动监听 `LocalizationMsg` 事件，语言切换时自动刷新文本与字体。同时支持 `UnityEngine.UI.Text` 和 `TextMeshProUGUI`。

```csharp
// 例：切换语言
LocalizationManager.Instance.ChangeLanguage(Language.en);

// 代码获取文本
string text = LocalizationManager.Instance.GetText("ui.start_button");
```

---

## 存档 — ArchiveManager

**命名空间**：`ZEngine.Module.Archive`  
**依赖**：`LogManager`  
**序列化**：MessagePack  
**存储路径**：`Application.persistentDataPath/Saves/`，槽位文件名为 `slot_{SlotName}_{ID}.sav`

### 定义存档 Slot

```csharp
[MessagePackObject]
public class PlayerSaveData : ArchiveSlotBase
{
    [Key(0)] public int Level;
    [Key(1)] public int Gold;

    public override void Init(string gameVersion, int schemaVersion) { Level = 1; Gold = 0; }
    public override void BeforeSerialize() { }
    public override void AfterDeserializae(string gameVersion, int schemaVersion) { /* 迁移/修复 */ }
}
```

`ArchiveSlotBase` 的公共字段：`ID`、`SlotName`、`SaveTime`、`TimeStamp`（均为 string，序列化时忽略），以及 `Init(gameVersion, schemaVersion)`、`BeforeSerialize()`、`AfterDeserializae(...)`、`GetFileName()`。

### ArchiveManager 方法

| 方法 | 说明 |
|------|------|
| `CreateNewSlot<T>()` | **必须先调用**：创建新槽位并保存，返回 `SlotInfo` |
| `SaveSync<T>(T slot)` | 同步保存（自动调用 `BeforeSerialize`） |
| `LoadSync<T>(string fileName)` | 同步加载（`fileName` = `SlotName_ID`），文件不存在返回 null，自动执行 `AfterDeserializae` |
| `GetSlot(string id)` | 从内存缓存取槽位对象 |
| `GetAllSlotInfos()` | 获取全部槽位信息（`List<SlotInfo>`） |

> 当前版本必须**先手动创建槽位**（`CreateNewSlot`）才能保存/加载，不会自动创建。

### 示例

```csharp
// 1. 创建新存档槽位
SlotInfo info = ArchiveManager.Instance.CreateNewSlot<PlayerSaveData>();

// 2. 加载并修改
var data = ArchiveManager.Instance.LoadSync<PlayerSaveData>(info.GetFileName());
data.Level = 10;

// 3. 保存
ArchiveManager.Instance.SaveSync(data);

// 4. 列出所有存档
foreach (var slot in ArchiveManager.Instance.GetAllSlotInfos())
    Debug.Log(slot.SlotName);
```

---

## 简易时间轴 — Timeline

**命名空间**：无（全局命名空间）  
**说明**：轻量顺序播放器，适合过场演出、技能展示等简单场景（不是 Unity 官方 Timeline 的封装）。

### 数据类

```csharp
// 资产（ScriptableObject）
public class TimelineAsset : ScriptableObject
{
    public List<TimelineTrack> tracks;
    public float duration = 10f;
}

// 轨道
public class TimelineTrack
{
    public string name = "Track";
    public List<TimelineClip> clips;
    public TrackType trackType;
}
enum TrackType { Animator, Sound, Effect, Transform }

// 片段
public class TimelineClip
{
    public string displayName = "Clip";
    public float startTime = 0f;
    public float duration = 1f;
    public Color color = Color.cyan;
    public UnityEvent onPlay;   // 播放到该片段时触发
}
```

### TimelinePlayer（MonoBehaviour）

| 成员 | 说明 |
|------|------|
| `timeline` | 引用的 TimelineAsset |
| `playhead` / `isPlaying` / `duration` | 播放头 / 是否播放中 / 总时长 |
| `Play()` | 从头播放 |
| `Stop()` | 停止 |

```csharp
// 挂到场景对象上，在 Inspector 指定 timeline 资产
public class MyCutscene : MonoBehaviour
{
    public TimelinePlayer player;
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
            player.Play();
    }
}
```

---

## 工具类

### EnumExtension（`ZEngine.Extension`）

```csharp
EAudioLayer[] layers = EnumExtension.GetValues<EAudioLayer>(); // 返回 List<EAudioLayer>
```

### ListExtension（`ZEngine.Extension`）

```csharp
list.Filter(predicate);          // 过滤 → 新 List
list.Map(selector);              // 映射 → 新 List
list.FlatMap(selector);          // 扁平映射
list.Reduce(func);               // 归约（空集合抛异常）
list.Reduce(seed, func);         // 带初值归约
list.ForEach(action);            // 遍历（含带 index 重载）
list.IsEmpty(); list.IsNotEmpty();
list.GetOrDefault(index); list.GetOr(index, defaultValue);
list.Slice(start, end);          // 切片
list.Sorted(); list.Sorted(comparison); list.Sorted(keySelector);
list.ReverseList(); list.DistinctList(); list.DistinctBy(keySelector);
list.MinBy(keySelector); list.MaxBy(keySelector);
list.RemoveWhere(predicate);     // 原地移除，返回是否移除
list.IndexOf(predicate); list.LastIndexOf(predicate);
list.AddRangeItems(params T[]); list.ShallowCopy(); list.ToArraySafe();
list.JoinStr(separator);         // 拼接字符串
```

### Vector3Extension（`ZEngine.Extension`）

```csharp
Vector3 v = new Vector3(1, 2, 3);
Vector2 xy = v.V3ToXY(); // (1, 2)
Vector2 xz = v.V3ToXZ(); // (1, 3)
Vector2 yz = v.V3ToYZ(); // (2, 3)
```

### ColorEx（`ZEngine.StructEx`）

```csharp
ColorEx c = new ColorEx(1f, 0.5f, 0f, 1f);
Color col = c.ConvertToColor();
ColorEx back = ColorEx.ConvertToColorEx(col);
```

### MathUtility / RandomUtility / HashUtility / FileUtility / PathUtility / GizmosUtility / AssemblyUtility（`ZEngine.Utility`）

```csharp
// 数学：点到线段的最短距离
float d = MathUtility.CalcDistanceFromPointToSegment(start, end, point);

// 随机
RandomUtility.SetSeed(42);
int r1 = RandomUtility.GetRandom(0, 100);   // [0, 100)
double r2 = RandomUtility.GetRandomDouble();

// 哈希（SHA1 / MD5 / CRC32，各有 String/File/Stream/Bytes 重载）
string sha = HashUtility.StringSHA1("some_key");
string md5 = HashUtility.FileMD5(filePath);
string crc = HashUtility.BytesCRC32(bytes);
uint c32 = CRC32Algorithm.Compute(bytes);

// 文件
string text = FileUtility.ReadFile(path);
FileUtility.CreateFile(path, text);
FileUtility.CreateDirectory(dir);
long size = FileUtility.GetFileSize(path);
string[] names = FileUtility.GetFilesName(dir, "*_fui.bytes");

// 路径
string p = PathUtility.GetRegularPath("a\\b\\c"); // a/b/c
string remote = PathUtility.GetRemotePath(path);  // file:/// 前缀
PathUtility.RemoveEmptyDirectory(dir);

// Gizmos（Scene 绘制）
GizmosUtility.DrawRect(center, size);
GizmosUtility.DrawCircle(center, radius, segments);
GizmosUtility.DrawSector(center, radius, angle, startAngle);
GizmosUtility.DrawPolygon(center, points);

// 程序集反射（MOD/扩展扫描常用）
List<Type> types = AssemblyUtility.GetTypes(AssemblyUtility.ZEngineAssemblyName);
List<Type> views = AssemblyUtility.GetAssignableTypes(asm, typeof(UBaseView));
List<Type> mods  = AssemblyUtility.GetAttributeTypes(asm, typeof(MyModAttribute));
Type t = AssemblyUtility.GetType("Namespace.ClassName");
```

### GameAssetPaths（`ZEngine.Config`）

集中定义资源路径常量，供 `locationRoot` 参数使用：

```csharp
GameAssetPaths.AssetRoot   // "Assets/GameAssets/"
GameAssetPaths.FGUIPath    // "FGUI/"
GameAssetPaths.Config_UI   // "Configs/UI/UIConfig.json"（FGUI 包依赖表）
GameAssetPaths.Hotfix      // "HotfixDlls/"

ResourceManager.Instance.InitializeAsync(out var pkg,
    locationRoot: GameAssetPaths.AssetRoot);
```

### ZEngineLog（`ZEngine.Core`）

框架内部日志与回调注册：

```csharp
ZEngineLog.Log("info");  ZEngineLog.Warning("warn");
ZEngineLog.Error("err"); ZEngineLog.Exception(ex.ToString());
// 追加回调 / 替换回调 / 移除
ZEngineLog.RegisterCallback((level, msg) => MySink(level, msg));
ZEngineLog.SetCallback(...);
ZEngineLog.RemoveCallback();
// ELogLevel 枚举：Log / Warning / Error / Exception
```

---

## 编辑器工具

**命名空间**：`ZEngine.Editor`（`Assets/Plugins/ZEngine/Editor/ZEngineTools.cs`）

Unity 菜单栏 → `ZEngineTools`：

| 菜单项 | 说明 |
|--------|------|
| `ZEngineTools/生成语言包` | 运行 `Assets/DataTables/gen.bat` 生成语言包 |
| `ZEngineTools/生成FGUI包依赖表` | 扫描 `Assets/GameAssets/UI/*_fui.bytes`，生成 UI 包依赖表到 `Assets/GameAssets/Configs/UI/UIConfig.json` |

`GenerateUIConfig()` 生成的依赖表正是 FGUI `PackageUtils.GetDependencies` 读取的 `Config_UI` 配置。

---

## 常见错误排查

| 错误信息 | 原因 | 解决方案 |
|---------|------|---------|
| `XXXManager 尚未创建，请先调用 ZEngineMain.CreateManager<XXX>()` | 访问 Instance 前未创建 Manager | 在 GameLauncher 中按依赖顺序创建 Manager |
| `XXXManager依赖于XXXManager` | Manager 创建顺序错误 | 确保依赖方先创建（见模块依赖图） |
| `XXXManager模块创建时缺少参数` | ResourceManager 未传 YooAsset 初始化参数、ObjectPoolManager 未传 CreateParameters | 传入对应参数 |
| `资源路径不能为空` | ResourceManager 的 location 为 null/空 | 检查调用方传入的路径参数 |
| `ZEngine的behaviour为null` | Initialize 传入了 null | 传入有效的 MonoBehaviour |
| `ZEngine已经被初始化` | Initialize 被调用两次 | 只在 Awake 中调用一次 |
| `参数priority不能是负数` | CreateManager 优先级为负 | 使用 0 或正整数 |
| `XXX类型管理器已经存在` | 同一类型 Manager 重复创建 | 检查启动流程是否重复 |
| `View [X] 缺少 [UIViewAttribute]` | UGUI View 类没标特性 | 添加 `[UIView]` |
| `无法加载 View [X]` | UGUI View 资源路径错误 | 检查 location 与 locationRoot 拼接后的路径 |
| `Can not transition A to B` | FSM 转换未在 FsmGraph 中登记 | 添加转换关系或设为 globalNode |
| `[Missing Text: xxx]` | 本地化未注册取数委托，或字段不存在 | 调用 `SetLocalizationData`，检查字段名 |
| `slot不存在` | 存档槽位 ID 错误，或未先 `CreateNewSlot` | 用 `GetAllSlotInfos()` 确认 ID |
| `GetText 失败，未设置获取文本的委托` | 本地化取数委托为空 | 先 `SetLocalizationData` |

---

## 模块依赖图

```
LogManager（无依赖，必须最先创建）
    ├── EventManager（依赖 LogManager）
    ├── TimerManager（依赖 LogManager）
    ├── HttpManager（依赖 LogManager）
    ├── MouseManager（依赖 LogManager）
    ├── ColliderManager（依赖 LogManager）
    ├── ArchiveManager（依赖 LogManager）
    ├── UIManager（FGUI，依赖 LogManager + ResourceManager）
    ├── ResourceManager（依赖 LogManager）
    │      ├── ObjectPoolManager（依赖 ResourceManager + LogManager）
    │      ├── AudioManager（依赖 ResourceManager + LogManager）
    │      ├── SceneManager（依赖 ResourceManager + LogManager）
    │      └── UUIManager（依赖 ObjectPoolManager + ResourceManager）
    └── LocalizationManager（依赖 LogManager + ResourceManager + EventManager）

NetworkManager（依赖 EventManager，内部用 EventManager.DelayMessage 派发网络事件）
```
