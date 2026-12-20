<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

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

