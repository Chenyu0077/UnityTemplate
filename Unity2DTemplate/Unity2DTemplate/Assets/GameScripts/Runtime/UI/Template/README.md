# Unity2DTemplate FairyGUI MVC 模板说明

本目录是后续新面板的**唯一参考实现**。复制或参照它时，先读本文件；完整代码规范见 [fairygui-dev MVC 规范](../../../../../../.opencode/skills/fairygui-dev/references/mvc-spec.md)。

> **受保护目录：不要删除、改名、移动或改成业务面板。**
>
> - `TemplateDemo.Open()` 被 `WorldSmokePlayModeTests` 使用，不是正式场景入口。
> - 修改 Template 必须同步 `mvc-spec.md`、`.opencode/skills/fairygui-dev/templates/mvc/` 和生成器测试。
> - 新增业务面板请复制结构到 `Runtime/UI/<模块>/`，不要直接在这里改。

- 入口组件：`UIProject/assets/Template/View/TemplateView.xml`
- 生成代码：`Assets/GameScripts/Runtime/AutoGenerate/FGUI/Template/`
- 业务代码：`Assets/GameScripts/Runtime/UI/Template/`
- 全自动发布：`python .opencode/skills/fairygui-dev/scripts/publish_fgui.py`
- MVC 骨架：`python .opencode/skills/fairygui-dev/scripts/generate_mvc.py --spec <绑定.json> --write`

---

## 1. 根组件契约（强制）

无论面板内部拆几层，契约只有一个：

```
XxxView（入口组件，放 View/，导出）
└── 发布后生成 UIXxxView : GComponent   ← 面板最上层类型
     └── ...（2 层、3 层、5 层都可以，都是它的后代）
```

- `BaseView._resName` 必须指向入口组件名；
- 所有节点都从生成的 `UIXxxView` 向下查找；
- `FGUIBinder` 注册的也是它；
- Controller / Model 不感知内部层数。

**内部层数不固定。** 按复杂度选择：

| 场景 | 建议 |
| --- | --- |
| 单卡片、内容不换、无独立滚动 | `View → panel` 两层 |
| 有独立滚动主体、可替换主体、多区块 | `View → layout → content` |
| Tab、详情、列表分区 | 继续拆 `section` / `list` / `detail` |

拆分的判据是“是否需要独立变化、独立滚动或复用”，不是凑层数。

---

## 2. 目录与职责

```
UI/Template/
├── View/TemplateView.cs
├── Controller/TemplateController.cs
├── Model/TemplateModel.cs
├── Model/TemplateItemData.cs
└── TemplateDemo.cs          受 PlayMode 测试引用的示例入口，禁止删除
```

| 层 | 负责 | 不负责 |
| --- | --- | --- |
| View | 绑定节点、布局适配、视觉刷新、列表渲染 | 绑交互事件、业务请求、保存数据 |
| Controller | 绑/解事件、订阅 Model、输入租约、派发请求 | 拼节点、复制业务规则 |
| Model | 界面状态、临时选择、事件通知、回收重置 | 持有 FGUI 对象、业务权威数据 |

### 策略选择

- 模态窗口：`EUILayer.Window_Layer`、`IsSingleton = true`、全屏根 + 居中卡片；
- HUD / 常驻：`EUILayer.Bottom_Layer`，不加全屏遮罩，不占用 `InputContext.Menu`；
- 多实例浮层：`IsSingleton = false`，用 `view.ID` 精确关闭；
- 边缘布局：不要照抄模板的 `SetSize(GRoot)` + 居中 relation，按需求写自己的适配。

---

## 3. 生命周期（`UIManager.OpenViewSync` 实际顺序）

```text
1. ReferencePool.Spawn<T>()        → View.Initialize()
2. InternalLoadSync()              → UIPackage.CreateObject
                                   → View.OnComplete()   ← 此时 Data 还未赋值
3. View.Show()
4. view.Data = model ?? Spawn(ModelType)
5. Data.Initialize()
6. controller.SetView(view)
7. controller.Initialize()         ← 主动完成首帧刷新
8. onViewOpened 回调
9. 每帧 controller.OnUpdate()
10. CloseView → controller.OnRelease() → view.OnRelease() → 入池
```

**两个必须记住的点：**

- `OnComplete()` 早于 `Data` 赋值，**不能在这里读 Model**；
- 首帧刷新放在 `Controller.Initialize()`，不要指望 `OnComplete()`。

---

## 4. 绑定规则

### View：只暴露节点

```csharp
public GList ItemList { get; private set; }
public GButton ConfirmBtn { get; private set; }

public override void OnComplete()
{
    var panel = Typed.m_panel;
    ItemList = panel.m_itemList;
    ConfirmBtn = panel.m_confirmBtn;
    ItemList.itemRenderer = RenderItem;   // 渲染属于 View
}
```

### Controller：绑/解事件

```csharp
_templateView.ItemList.onClickItem.Add(OnItemClicked);
_templateView.ConfirmBtn.onClick.Add(OnConfirmClicked);
// OnRelease 成对 Remove
```

不要把 `onClick.Add` 写进 View。这样 Controller 是唯一知道“点了会怎样”的地方，View 保持纯展示。

---

## 5. Model 规则

- 只存界面状态（列表数据、选中索引、忙碌标记、状态文案）；
- 变化通过 `Changed` 通知，Controller 负责刷新；
- `OnRelease()` 清空数据、清空事件、恢复默认值；
- 不持有 `GObject`、`GList` 等 FGUI 对象，避免界面销毁后仍被引用。

`SetItems` 是**整批替换**：索引仍有效则保留，越界才清 -1。需要“换数据即清选”时，调用方在 `SetItems` 后显式 `Select(-1)`。

---

## 6. 输入规则

- 统一走 `GameInput`，不写 `Input.GetKeyDown`；
- 只有**模态面板**才占用 `InputContext.Menu`；
- 必须判断自己是否在最上层（`GetChildIndex == numChildren - 1`），否则同一层多个面板会抢输入；
- `OnRelease()` 必须释放输入租约。

HUD、侧边栏、非模态浮层不要照抄 `TemplateController.OnUpdate()` 的输入块。

---

## 7. 列表规则

- 需要被 `GList` 选中的条目，Button 必须是 `Radio` 或 `Check`；
  `ButtonMode.Common` 下 `GButton.selected` 是空操作，列表永远选不中；
- 用 `numItems + itemRenderer` 渲染，由 View 负责条目视觉；
- `selectedIndex` 由 Model 驱动，Controller 负责把点击写回 Model；
- 空状态用 Controller 切换，不要靠隐藏列表元素硬凑；
- 整批替换数据后如需回到顶部，在 View 里调用 `ItemList.scrollPane?.ScrollTop()`，
  但不要每次选中都滚，否则用户点一条列表就跳回顶部。

---

## 8. 异步规则

异步请求放在 Controller，不在 View/Model：

```csharp
private int _requestVersion;

private async UniTaskVoid LoadAsync()
{
    int version = ++_requestVersion;
    var data = await service.LoadAsync();
    if (_view == null || version != _requestVersion) return;   // 已关闭或被新请求覆盖
    _templateModel?.SetItems(data);
}
```

- 每次请求递增版本号，回调时比对，避免旧结果覆盖新界面；
- 在 `OnRelease()` 里释放取消令牌、清空版本号；
- 不要在 `async` 回调里直接访问已销毁的 `GObject`。

---

## 9. 新增面板步骤

1. **FGUI 源工程**：新建包 `Xxx`，入口组件 `XxxView` 放 `View/`，导出需要被业务访问的子组件；
2. **全自动发布**：运行 `publish_fgui.py`（默认生成代码、刷新全部源包并维护 `FGUIBinder`）；
3. **生成代码**：确认 `AutoGenerate/FGUI/Xxx/` 出现 `XxxBinder.cs` 与 `UIXxx*.cs`；
4. **注册 Binder**：确认 `UI/Common/FGUIBinder.cs` 包含 `XxxBinder.BindAll()`（发布脚本默认幂等维护）；
5. **登记依赖**：在 `Assets/GameAssets/Configs/UI/UIConfig.json` 追加 `"Xxx": []` 或依赖的公共包；
6. **写 MVC**：用 `generate_mvc.py --spec <绑定.json> --write` 生成骨架，或按本目录复制三个脚本；
7. **绑定**：View 用 typed 成员暴露节点，Controller 绑事件，Model 只存状态；
8. **验证**：编译 + PlayMode 断言（生成类型、列表数量、选中、空状态）；
9. **视觉验收**：1920×1080、1280×720、超宽比例。

---

## 10. 发布与生成物

- 生成目录：`Assets/GameScripts/Runtime/AutoGenerate/FGUI/`；
- 生成代码每次发布都会覆盖，**不能手改**；
- 组件改名/删除后要检查旧 `.cs` 是否残留；
- `FGUIBinder.BindAll()` 在 `GameLauncher.Start()` 中全局调用一次，早于任何 UI 创建；
- 重复调用是幂等的（URL 覆盖），不要在每次打开 View 时调用。

---

## 11. 验收清单

- [ ] `view.GetView() as UIXxxView` 不为 null；
- [ ] 列表数量、顺序、文案与 Model 一致；
- [ ] 选中态与 `selectedIndex` 同步；
- [ ] 空数据时切到空状态页，按钮禁用正确；
- [ ] 打开/关闭/重复打开无重复事件、无残留输入租约；
- [ ] `OnRelease` 后没有 Model/事件/GObject 残留引用；
- [ ] 1920×1080、1280×720、超宽比例无裁切和重叠。
