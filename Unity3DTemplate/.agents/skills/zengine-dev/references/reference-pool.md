<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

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

