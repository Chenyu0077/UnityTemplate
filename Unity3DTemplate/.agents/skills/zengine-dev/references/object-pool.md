<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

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

