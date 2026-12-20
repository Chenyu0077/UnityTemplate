# Unity3DTemplate FairyGUI MVC 代码规范

本规范约束 `Assets/GameScripts/Runtime/UI/<模块>/{View,Controller,Model}` 下的业务脚本。**唯一参考实现是 `Assets/GameScripts/Runtime/UI/Template/`**；新增面板先读它的 `README.md` 与三个脚本，再按本规范落地。

> **Template 保护规则**
>
> - `Runtime/UI/Template/` 是可运行、可编译、被 PlayMode 测试引用的参考实现，**禁止删除、改名、移动或改成业务面板**。
> - 不要为了“清理示例”移除 `TemplateView`、`TemplateController`、`TemplateModel` 或 `TemplateDemo`；`TemplateDemo.Open()` 被 `WorldSmokePlayModeTests` 使用。
> - 修改 Template 必须同步更新本规范、`templates/mvc/` 生成器模板和 `scripts/tests/test_tools.py`，并跑 Unity 编译与 PlayMode 测试。
> - Template 当前不在任何正式场景或构建入口中；它只作为参考和测试夹具，不应被误接到玩家流程。

## 1. 目录、命名与产物

```text
Assets/GameScripts/Runtime/UI/<模块>/
├── View/<Name>View.cs          业务显示层
├── Controller/<Name>Controller.cs  交互层
├── Model/<Name>Model.cs        界面状态
└── Model/<Name>ItemData.cs     列表行等只读展示数据（按需）

Assets/GameScripts/Runtime/AutoGenerate/FGUI/<包>/
├── <包>Binder.cs               FairyGUI 发布生成，禁止手改
└── UI<组件>.cs                 FairyGUI 发布生成，禁止手改
```

- 业务类统一 `namespace GameScripts.UI`，`public sealed`；生成类命名空间为 `GameScripts.Generate.FGUI.<包>`。
- 业务类前缀 `<Name>` 与 View/Controller/Model 后缀固定；MVC 三类同名，便于按名称检索。
- 生成代码是发布产物，每次发布覆盖；不得把业务逻辑写进 `AutoGenerate/FGUI`。
- `UIProject/plugins/fgui-automation` 与 `publish_fgui.py` 负责发布和生成；业务脚本由 `generate_mvc.py` 起骨架后人工补全。
- 生成器的 View/Controller/Model 骨架位于 `.opencode/skills/fairygui-dev/templates/mvc/`，由 `generate_mvc.py` 从文件读取；模板使用 `@@KEY@@` 占位符，缺模板或残留占位符时拒绝生成。

## 2. 唯一入口契约

无论面板内部拆几层，运行时只有一个入口组件：

```text
<Name>View（源工程 View/ 下的入口组件，导出）
└── 发布后生成 UI<Name>View : GComponent
     └── ...（任意层级的子组件）
```

- `BaseView._resName` 指向入口组件名；`_pkgName` 指向源包名。
- `FGUIBinder.BindAll()` 必须早于任何 `UIPackage.CreateObject`，由 `GameLauncher` 调用一次。
- 注册 Binder 后，`_view` 的实际类型就是 `UI<Name>View`；未注册时 `Typed` 为 null，View 必须显式抛错而不是静默空引用。
- 内部层数按“是否需要独立变化、独立滚动或复用”决定，不凑层数。跨包引用的组件不会被 FairyGUI 强类型化（生成字段是 `GComponent`），需要时显式强转。

## 3. 生命周期（以 `UIManager.OpenViewSync` 为准）

```text
1. ReferencePool.Spawn<T>()        → View.Initialize()
2. InternalLoadSync()              → UIPackage.CreateObject
                                   → View.OnComplete()     此时 Data 还未赋值
3. View.Show()
4. view.Data = model ?? Spawn(ModelType)
5. Data.Initialize()
6. controller.SetView(view)
7. controller.Initialize()         → 主动完成首帧刷新
8. onViewOpened 回调
9. 每帧 controller.OnUpdate()
10. CloseView → controller.OnRelease() → view.OnRelease() → 入池
```

两条硬约束：

- `OnComplete()` 早于 `Data` 赋值，**不能在这里读 Model**；只绑定节点、布局和视觉初始状态。
- 首帧刷新放在 `Controller.Initialize()`；不要假设 `BaseView.Data` 会自动触发字段级刷新。

## 4. 三层职责

| 层 | 负责 | 不承担 |
|---|---|---|
| View | 获取组件、布局适配、视觉状态、列表渲染、`Refresh(Model)` | 绑定交互事件、业务请求、保存数据、持有权威业务数据 |
| Controller | 绑定/解绑事件、订阅 Model、输入租约、发起业务请求、驱动刷新 | 拼节点、复制业务规则、保存业务数据 |
| Model | 界面状态、临时选择、`Changed` 通知、回收重置 | 持有 `GObject`/`GList` 等 FGUI 对象、复制背包/建造/联机权威数据 |

### View

- 继承 `BaseView`；需要 FairyGUI 窗口能力时用 `BaseWindow`，不自行新增业务中间基类。
- `Initialize()` 配置 `_pkgName`、`_resName`、`ModelType`、`ControllerType`、`LayerType`、`IsSingleton`、`CanRemoved`。
- `OnComplete()` 绑定节点；typed 模式先检查生成类型，再取成员；布局适配在此完成，但不要读 Model。
- `Refresh(Model)` 更新全部视觉状态：文本、选中、可用性、空状态、列表。**空 Refresh 视为未完成**。
- 列表的 `itemRenderer` 属于 View；Controller 只决定数据与选中索引。
- typed 绑定失败要抛出带组件路径的 `InvalidOperationException`，不要返回 null 后继续运行。
- 保留现有 `GetChild` 路径写法的旧面板可继续维护；新面板优先 typed 绑定。

### Controller

- 继承 `BaseController`；`Initialize()` 中把 `_view` 转为具体 View，缺失时立即抛错。
- 所有 `onClick` / `onChanged` / `onClickItem` 在此绑定，`OnRelease()` 必须成对解除。
- 订阅 `_view.OnChanged` 处理 Model **引用替换**；订阅 `Model.Changed` 处理字段变化。两者职责不同，不能只做其一。
- `DataChanged` 必须先解除旧 Model 订阅、更新 `_model`、再订阅新 Model，最后主动刷新一次。
- 异步请求放在 Controller；回调必须检查 View 是否仍有效，并用请求版本号防止旧结果覆盖新界面。
- 只有模态面板才占用 `InputContext.Menu`；非模态浮层、HUD 不照抄。占用的输入租约在 `OnRelease()` 释放。

### Model

- 继承 `BaseModel`；只保存界面状态和临时选择。
- 提供 `event Action Changed` 与 `protected void Notify()`；字段变化方法内部调用 `Notify()`，相同值不重复通知。
- 数据集合用 `IReadOnlyList<T>` 暴露，通过整体替换方法（如 `SetItems`）更新；越界选中及时清为 -1。
- `OnRelease()` 清空集合、选中、忙碌标记并置空事件，避免引用池复用旧状态。
- 不持有 FGUI 对象；需要展示 FGUI 组件类型时，只让 View 在渲染时转换。

## 5. 绑定规格与生成器

新面板默认使用发布生成代码 + typed 绑定。绑定规格放在任务临时目录：

```json
{
  "module": "Crafting",
  "name": "Crafting",
  "package": "Crafting",
  "component": "CraftingView",
  "base": "view",
  "layer": "Middle_Layer",
  "bindingMode": "typed",
  "bindings": [
    {
      "property": "RecipeList",
      "path": "layout/recipeList",
      "summary": "当前分类的配方列表。"
    },
    {
      "property": "CloseBtn",
      "path": "layout/closeBtn",
      "close": true
    }
  ]
}
```

- `bindingMode: "typed"`：从 `AutoGenerate/FGUI/<package>/UI<component>.cs` 解析 `m_<节点名>` 成员链，生成 `Typed.m_layout.m_closeBtn`；`type` 可省略（使用生成类型），也可显式指定基础类型（如 `GButton`）；生成成员为 `Controller`/`Transition` 时同样按真实类型绑定。
- `bindingMode: "path"`：旧面板兼容模式，必须提供 `type`，生成 `FindComponent("layout/closeBtn")`。
- `path` 以入口组件为根，不含入口本身；中间节点必须导出为组件，否则 typed 链无法穿过。
- `close: true` 只允许一个按钮，用于关闭当前 `View.ID`；关闭按钮类型必须是 `GButton` 或导出的按钮组件。
- `layer` 必须是真实 `EUILayer`；`base: "window"` 固定 `Window_Layer`。
- 生成器默认只预览：

```powershell
python .opencode/skills/fairygui-dev/scripts/generate_mvc.py --spec Unity3DTemplate/Temp/Crafting.bindings.json
python .opencode/skills/fairygui-dev/scripts/generate_mvc.py --spec Unity3DTemplate/Temp/Crafting.bindings.json --write
```

模板默认读取 `.opencode/skills/fairygui-dev/templates/mvc/`；需要试验其他骨架时用 `--templates <目录>`，不要直接改 `generate_mvc.py` 中的字符串。

任何目标已存在时拒绝覆盖；已有面板局部修改，保留 `.meta`。生成器不补业务、不改加载常量、不登记包依赖、不启动 Editor。生成成功不等于 Unity 已编译或界面可加载。

## 6. 列表、交互与输入

- 需要被 `GList` 选中的条目，Button 模式必须是 `Radio` 或 `Check`；`Common` 模式下 `selected` 是空操作。
- 使用 `numItems` + `itemRenderer`，或 `AddItemFromPool` + 完整刷新；复用条目每次重置选中、图标、数量和事件。
- 每个操作只定义一个明确结果；悬停只做提示，选中保持状态。
- Esc/Cancel 先关闭最上层操作，再关闭面板，不能一次按键穿透多个界面。
- 模态面板使用可命中遮罩阻止底层点击；HUD/侧边栏只阻挡实际 UI 区域。
- 键盘操作统一接 `GameInput`/`InputRouter`，不写 `Input.GetKeyDown`。
- `InputUiBridge` 已处理文本焦点与指针遮挡；装饰节点关闭触摸，交互区域必须可命中。

## 7. 适配与视觉

- 设计分辨率 1920×1080；明确根组件的适配策略，固定元素用 Relations 表达跟随。
- `UIManager` 已设置全局缩放。采用“全屏根 + 设计画布等比居中”的面板必须只缩放一次，避免叠加缩放。
- 弹出列表、详情和 Tooltip 在屏幕边缘自动调整位置，保证内容与操作按钮可见。
- 按钮区分正常、悬停、按下、禁用；有选择行为时补选中状态。禁用状态同时阻止操作。
- 长文本明确换行、截断或滚动策略；图标统一尺寸与边距；可拉伸背景设置九宫格。
- 长列表使用 `GList`；大量条目使用虚拟列表。

## 8. 回收与异步

- View/Controller/Model 会进入引用池，`OnRelease()` 必须对称清理：事件、业务订阅、输入租约、Tween、取消令牌、动态组件、选中项、临时引用。
- 异步结果返回时检查 `_view != null` 与请求版本；已关闭或复用的界面不能接收旧结果。
- 退出面板时停止动效并清空 FGUI 节点引用，再调用基类释放。
- 类、接口和公共 API 使用多行中文 XML 注释；复杂生命周期说明原因与顺序。

## 9. 验证清单

- [ ] `Typed` 不为 null；`FGUIBinder.BindAll()` 已注册该包。
- [ ] 未修改/移动/删除 `Runtime/UI/Template/` 参考实现；如确需修改，已同步规范、模板和测试。
- [ ] `OnComplete` 没有读取 Model；首帧刷新在 Controller。
- [ ] 字段变化通过 `Model.Changed` 触发，Model 引用替换通过 `DataChanged` 处理。
- [ ] 所有事件、输入租约、异步回调和动态组件在 `OnRelease` 对称释放。
- [ ] 列表数量、顺序、选中、空状态与 Model 一致；复用条目无残留状态。
- [ ] 1920×1080、1280×720、超宽比例无裁切、重叠和屏幕外按钮。
- [ ] 关闭、重复打开、切换分类后没有重复监听、残留遮罩或输入阻塞。
- [ ] Unity 已编译，并通过真实入口打开验证；生成器预览或编辑器预览都不算验收。
