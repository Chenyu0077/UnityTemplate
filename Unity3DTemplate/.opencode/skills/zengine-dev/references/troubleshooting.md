<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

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

