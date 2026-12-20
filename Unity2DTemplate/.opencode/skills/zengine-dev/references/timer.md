<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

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

