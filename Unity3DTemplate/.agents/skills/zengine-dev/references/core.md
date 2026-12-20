<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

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

