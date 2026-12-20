# FairyGUI 制作规范

适用于 Unity2DTemplate 的 FairyGUI 源工程、资源发布和 Unity 业务接入。供策划、美术、程序及 AI 制作界面时共同使用。具体界面的功能、风格和交互另写需求，本文件约束制作方式，是本 skill 的规范正文；原项目文档仅保留入口。MVC 代码细节见 [MVC 代码规范](mvc-spec.md)，发布与刷新见 [绘制与发布流程](authoring-publish.md)。

## 1. 项目基准

| 项目 | 当前约定 |
|---|---|
| Unity | 2022.3 LTS，具体版本以 `ProjectSettings/ProjectVersion.txt` 为准 |
| UI 框架 | FairyGUI + ZEngine `UIManager`，保留项目已有的其他 UI 框架 |
| 设计工程 | `<Unity 工程父目录>/UIProject/UIProject.fairy`，与 Unity 工程同级 |
| 设计分辨率 | 1920 × 1080 |
| 发布资源目录 | `Assets/GameAssets/UI/FGUI/` |
| 业务代码 | `Assets/GameScripts/Runtime/UI/<模块>/View、Controller、Model/` |
| 包依赖配置 | `Assets/GameAssets/Configs/UI/UIConfig.json` |
| 现有参考 | MainMenu、Settings、Mod；均按 MVC 组织 |

发布目录、加载常量、源资源和编辑器位置以 `project_check.py` 本次检查及当前源码为准，不把某次工作区缺失记录固化为制作规范。

## 2. 开始制作前的输入

每个界面先明确以下内容，再制作组件：

1. **用途与入口：**谁打开、何时打开、是否常驻、如何关闭。
2. **结构：**组件树、面板相对位置、哪些区域滚动、哪些组件复用。
3. **状态：**默认、悬停、选中、禁用，以及按业务需要的空列表、加载、失败、锁定状态。
4. **操作：**点击、悬停、拖拽、快捷键、确认与取消的响应及优先级。
5. **数据：**字段、数据来源、刷新时机、操作成功与失败后的反馈。
6. **适配：**锚点、拉伸或等比缩放策略、最小可用尺寸。

未提供美术稿时先制作可交互的布局稿，使用统一占位资源。将临时资源标明，不以静态截图代替可运行界面。

## 3. 源工程、包与命名

- 固定布局、按钮、列表项、状态和动效优先在 FairyGUI 源工程中制作；发布的 `.bytes`、图集和生成代码不得作为手工修改入口。
- 当前按公共包和功能模块分包：`Common` 保存通用按钮、下拉框、滑条、基础确认框；`MainMenu`、`Settings`、`Mod`、`Crafting` 分别保存主菜单、设置、MOD 和工具制作菜单。各业务包仅单向依赖 `Common`，业务包之间避免互相引用。共用图标有实际资源后再按需创建 `ItemIcons`，不提前创建无内容的包。
- 包内辅助组件统一放 `Com/`，最终入口组件统一放 `View/`；专属图片放 `Images/`。当前入口分别为 `MainMenu/View/MainMenuView`、`Settings/View/SettingsView`、`Mod/View/ModView`、`Crafting/View/ToolMenuView`。运行时 `_resName` 仍为组件名，不包含源文件夹路径。
- 包、面板和可复用组件使用表达用途的 PascalCase，如 `SettingsView`、`ModListItem`、`ConfirmDialog`；所有子节点、分组、控制器和动效使用有意义的 camelCase，如 `closeBtn`、`recipeList`、`detailPanel`、`selection`、`panelEnter`，包括未被业务代码访问的装饰节点。
- 名称以清晰、简短为准，允许常见单词或类型后缀简写，如 `Button` → `Btn`、`Text` → `Txt`、`Image` → `Img`、`Background` → `Bg`、`Component` → `Com`。例如 `closeBtn`、`titleTxt`、`itemImg`、`panelBg`，C# 对应属性可用 `CloseBtn`；不要求把每个单词写全。同一模块内相同含义使用一致写法，避免难以理解的单字母缩写。
- 名称应说明功能、内容或位置，尽量不用 `xxx0`、`xxx1`、`n0`、`component1`、`button1`、`text2` 等自动编号或无语义名称。同类元素优先用用途区分，例如 `confirmBtn`／`cancelBtn`、`masterVolSlider`／`musicVolSlider`。
- 数字仅在具有明确业务顺序或含义时使用，如 `quickSlot1`；不要仅靠数字区分不同用途。FairyGUI 内部资源 ID、节点 ID 和框架要求的固定名称保持其格式，不为满足展示命名规则修改内部标识。
- 已有名称可继续沿用，不仅为缩短名称批量重命名。重命名或移动组件时同步更新源码引用，保留包与资源 ID、Unity `.meta` 及 GUID，避免删除后重建已有资源。
- 公共按钮、物品格、材料条等做成可复用组件；通过属性或组件控制器表达差异。
- FairyGUI 的 Controller 管理视觉状态；C# 的业务 Controller 管理交互流程，两者职责分开。
- 发布设置保持代码生成为开启：`Publish.json` 的 `codeGeneration.allowGenCode` 与包级 `<publish genCode="true">` 共同生效，生成目录为 `Assets/GameScripts/Runtime/AutoGenerate/FGUI/<包>/`。生成类 `UI<组件>` 和 `<包>Binder` 禁止手改；业务层通过 `FGUIBinder.BindAll()` 注册后使用 typed 绑定。
- 需要被业务直接访问的子组件设置“导出”，否则生成代码只暴露入口的直接成员，typed 链无法继续向下。旧面板可继续用节点路径 `GetChild`，新面板默认 typed。

## 4. 布局与视觉状态

- 以 1920 × 1080 设计，明确根组件和各区域的适配方式；固定元素用 Relations 表达跟随关系。
- `UIManager` 已设置全局缩放。现有 Main、Settings、Mod 的 View 还对设计画布执行等比缩放和居中；新增界面须选定自己的策略，避免叠加缩放造成重复适配。
- 设置、MOD 的源组件采用 `layout/content/closeButton` 结构，由各自 View 绑定；HUD、侧边制作栏按屏幕边缘布局，不机械套用全屏菜单结构。
- 弹出列表、详情和 Tooltip 在屏幕边缘应调整位置，保证内容与操作按钮可见。
- 按钮应区分正常、悬停、按下、禁用；有选择行为时补充选中状态。禁用状态同时阻止操作。
- 不可用配方仍可查看原因；材料不足、未解锁和处理中应使用不同反馈。
- 文本明确换行、截断或滚动策略，检查中文字体、长名称和数量变化。图标统一尺寸与边距，背景适合拉伸时设置九宫格。
- 长列表使用 `GList`；需要展示大量条目时采用虚拟列表。复用条目每次完整刷新，避免残留选中态、数量、图标或重复事件。

## 5. 交互与输入

- 每个操作只定义一个明确结果。悬停用于提示，选中用于保持状态；需要经过多个面板移动鼠标时，不因短暂离开单个控件而误关闭。
- Esc／Cancel 优先关闭当前最上层操作，例如先取消放置、再关闭详情或面板，避免一次按键穿透多个界面。
- 模态面板使用可命中的遮罩阻止底层点击；HUD 和侧边栏只阻挡实际 UI 区域，不添加无需求的全屏输入遮罩。
- 需要键盘操作时接入 `GameInput`／`InputRouter`，不另写一套 `Input.GetKeyDown`。存在多个输入面板时，只让当前最上层的有效面板处理对应操作。
- 当前 `InputContext` 会限制玩法操作。侧边栏是否允许角色继续移动需要单独设计，不能直接照搬模态菜单的阻塞方式。
- `InputUiBridge` 已负责 FairyGUI 文本焦点与指针遮挡检测。装饰节点应关闭触摸，交互区域须可命中，验证 UI 点击不会同时触发攻击、交互或建筑放置。
- 建筑菜单切换到场景预览时，明确菜单收起、输入上下文交接及取消后的返回状态。UI 发出建造请求，材料校验、扣除和落点有效性由业务系统负责；联机操作仍须权威端校验。

## 6. Unity 业务接入

| 层 | 负责 | 不承担 |
|---|---|---|
| View | 获取组件、更新显示、布局与表现 | 存档写入、物品扣除、网络权威判断 |
| Controller | 绑定事件、发起业务请求、处理结果、驱动刷新 | 复制一套物品、建造或联机规则 |
| Model | 界面数据和临时选择状态、回收重置 | 持有已销毁的 UI 对象 |

- View 继承 `BaseView`；需要框架窗口能力时使用 `BaseWindow`。布局与节点绑定由对应 View 负责，不默认增加业务专用中间基类。
- 发布生成代码后，`_view` 的实际类型是 `UI<组件>`。新面板在 View 内声明 `private UI<组件> Typed => _view as UI<组件>;`，`OnComplete()` 先检查 Typed 非空，再绑定生成成员；不要忽略 null 后继续运行。
- 在 `Initialize()` 中配置 `_pkgName`、`_resName`、`ModelType`、`ControllerType` 及层级、单例策略；在 `OnComplete()` 中获取已创建的组件。
- `OnComplete()` 早于业务 Controller 初始化，不在这里假定 Model 已准备完成。Controller 完成绑定后主动刷新一次，再响应数据变化。
- `BaseView.Data` 的 `OnChanged` 只在数据引用改变时触发；修改 Model 字段后通过 Model 的 `Changed` 事件通知，不能假定自动绑定。
- 启动阶段必须调用 `FGUIBinder.BindAll()`，新包同时加入其中；漏注册时 `CreateObject` 返回普通 `GComponent`，`as UI<组件>` 会静默为 null。发布脚本可幂等维护该文件。
- 通过 `UIManager.Instance.OpenViewSync<T>()` 或 `OpenViewAsync<T>()` 打开，通过 `CloseView(view.ID)` 关闭具体实例，不在业务中绕过管理器创建整套窗口生命周期。
- 层级沿用 `EUILayer`。独立菜单目前使用 `Window_Layer`；高于该层的 View 会触发管理器隐藏窗口，选层前检查遮挡行为。`BaseWindow` 保持窗口层，不自行改挂 `GRoot`。
- View、Controller、Model 会进入引用池。事件、业务订阅、输入租约在 `OnRelease()` 对称解除，取消未完成操作，停止动效并清空引用、选中项和临时状态，再调用适用的基类释放方法。
- 动态创建组件须明确释放方。异步结果返回时检查界面是否仍有效，避免关闭或复用后的界面收到旧请求结果。
- 类、接口和公共 API 添加多行中文 XML 注释；复杂生命周期说明原因和执行顺序，不逐行复述代码。

## 7. 发布与交付

1. 保存完整源工程并确认包内资源齐全，运行 `publish_fgui.py` 全自动刷新、发布 `.bytes`、图集和生成代码；不要使用免费版不可用的 `-batchmode`。
2. 核对脚本输出：描述文件头、时间戳、图集和生成代码均属于本次发布；目标目录已有 `.meta` 保留。
3. 核对 YooAsset 的 `DefaultPackage` 收集项，确保描述文件、图集和运行时图标地址可加载；不要仅凭 Unity 中能看到文件判断接入成功。
4. 维护 `UIConfig.json` 中的包依赖和 `FGUIBinder` 注册，依据当前源包真实引用登记，避免循环依赖。发布脚本只自动维护 `FGUIBinder`，包依赖仍需按真实引用确认。
5. 保持源工程、发布文件、生成代码、组件名称和业务绑定同步提交；生成物只通过发布流程更新。
6. 源码编译及运行验证使用本项目 [Unity CLI 规程](../../unity-cli/references/operations.md)。只有文档修改时检查内容与链接，无需启动 Editor。

交付时附组件树、状态／操作说明、修改文件清单和截图；标明实际运行过的验证与尚未完成的部分。

## 8. 验收清单

- [ ] 面板、组件及各类节点名称简短可读且表达用途，常见简写保持一致，本次新增或修改的对象尽量无自动编号名；重命名已同步源引用、绑定路径和 MVC 代码。
- [ ] 源组件可在 FairyGUI 编辑器继续编辑，发布资源与源码绑定一致。
- [ ] 全自动发布结果为成功，`.bytes` 文件头、时间戳、图集和生成代码均属于本次发布；`FGUIBinder` 已注册新包。
- [ ] 通过 UIManager 从真实入口打开，缺包、缺图或节点命名错误可被发现。
- [ ] typed 绑定在 `Typed` 为空或成员缺失时明确抛错，不会静默空引用。
- [ ] 检查 1920 × 1080、1280 × 720 和超宽比例；无裁切、拉伸、重叠及屏幕外按钮。
- [ ] 默认、悬停、选中、禁用及业务异常状态完整，反馈与实际操作结果一致。
- [ ] Esc、关闭按钮、点击遮罩和场景操作互不穿透，文本输入不会触发玩法快捷键。
- [ ] 反复打开、关闭、切换分类和场景后，没有重复监听、残留遮罩、输入阻塞或旧异步回调。
- [ ] 长列表、空数据、长文本和实时数据变化正常；联机界面分别检查主机与客户端权限。

参考实现：[MainMenuView](../../../../Unity2DTemplate/Assets/GameScripts/Runtime/UI/MainMenu/View/MainMenuView.cs)、[SettingsController](../../../../Unity2DTemplate/Assets/GameScripts/Runtime/UI/Settings/Controller/SettingsController.cs)。旧说明与当前源码不一致时，以源码和实际验证为准。
