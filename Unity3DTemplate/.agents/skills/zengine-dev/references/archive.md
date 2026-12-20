<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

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

