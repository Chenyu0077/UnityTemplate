---
name: fairygui-dev
description: 在 Unity2DTemplate 中按项目规范创建或修改 FairyGUI 源工程面板，使用项目插件全自动发布 .bytes、图集与 C# 绑定代码并自动刷新所有源包，再按 typed MVC 规范生成和接入 View、Controller、Model。用于 FairyGUI 面板绘制、状态与交互制作、全自动发布/刷新及 MVC 接入；不替代已有 UGUI 或 UI Toolkit 界面的工作流。
---

# FairyGUI 面板制作（Unity2DTemplate）

交付可继续编辑的 FairyGUI 源组件、由真实编辑器生成的发布资源和绑定代码，以及遵循 ZEngine 生命周期与 typed MVC 规范的业务脚本。根据用户范围执行：只创建 skill、只设计、只改源组件时，不自动扩展为发布或业务接入。

## 先读规范和当前实现

创建或修改面板时读取：

- [项目制作规范](references/project-conventions.md)：布局、命名、状态、输入和交付规则；
- [MVC 代码规范](references/mvc-spec.md)：唯一参考实现、生命周期、typed 绑定和生成器契约。

仅发布既有资源时按发布流程检查，无需重复通读绘制规则。按需读 [项目开发代理约定](../../agents/developer.md) 和受影响 View／Controller／Model；实际路径与资源完整性由预检及当前源码确认，不沿用历史检查结论。

从仓库根目录（包含 `.opencode/` 的目录）开始：

```powershell
python .opencode/skills/fairygui-dev/scripts/project_check.py
```

脚本仅检查工程、源资源、发布路径、加载常量和编辑器位置，不写文件、不发布。其他工作区显式传 `--project`，设计工程或编辑器不在约定位置时传 `--ui-project`、`--editor`。

约定入口：

- 设计工程：Unity 工程同级 `UIProject/UIProject.fairy`。
- 发布目录：`Assets/GameAssets/UI/FGUI/`；包依赖：`Assets/GameAssets/Configs/UI/UIConfig.json`。
- 业务脚本：`Assets/GameScripts/Runtime/UI/<模块>/{View,Controller,Model}/`，命名空间沿用 `GameScripts.UI`。
- 生成代码：`Assets/GameScripts/Runtime/AutoGenerate/FGUI/<包>/`，命名空间 `GameScripts.Generate.FGUI.<包>`，禁止手改。
- MVC 骨架模板：`.opencode/skills/fairygui-dev/templates/mvc/`，由 `generate_mvc.py` 读取。
- 基类和管理器：`Assets/Plugins/ZEngine/Runtime/Manager/Managet.UI/FGUI/`。
- 唯一 MVC 参考：`Assets/GameScripts/Runtime/UI/Template/`；新面板用 typed 绑定，旧面板可保留 `GetChild` 写法。

检查失败时仍可完成不依赖该问题的布局设计和源码工作；缺源文件、编辑器不可用或真实发布失败时，明确对应阶段未完成，不用手写二进制或替代工具伪装发布成功。

## 制作流程

### 1. 确定面板契约

从用户需求和现有界面确定：模块／包／入口组件名、组件树、屏幕布局、状态、操作、数据来源、适配和关闭优先级。先在进度说明中给出精简结构与关键假设；只询问确实影响实现且无法推断的信息，常规可逆选择直接推进。

面板、组件及子节点使用简短且表达用途的名称，允许 `closeBtn`、`titleTxt` 等常见简写；避免 `xxx0`、`button1` 等无语义编号。输出的节点名、类型和路径必须同时服务于源工程、生成代码和 C# 绑定。需要业务直接访问的子组件要导出，否则 typed 绑定链无法穿过。模态菜单、侧边栏和 HUD 分别设计输入占用，不把全屏遮罩应用到所有界面。

### 2. 在 FairyGUI 源工程制作

读取 [绘制与发布流程](references/authoring-publish.md)。使用已连接的 FairyGUI 编辑器工具，或修改其原生 `package.xml`、组件 XML、图片等源资源；编辑器工具必须先发现实际能力，不能假定已有 MCP、插件或 GUI 自动化权限。

固定布局、公共组件、视觉状态和动效保留在源工程，不能把整个面板改成 Unity 中运行时拼控件。源 XML 从同版本实际组件或编辑器保存样本出发；新增包／组件保持资源 ID 唯一及引用正确。补齐需要的状态后，在编辑器中打开检查和预览。

### 3. 全自动发布与刷新

默认使用项目插件，不依赖免费版不可用的 `-batchmode`：

```powershell
# 全部包发布 + 生成 C# + 发布前刷新全部源包 + 校验 + 自动维护 FGUIBinder
python .opencode/skills/fairygui-dev/scripts/publish_fgui.py

# 指定包（依赖包一并指定）
python .opencode/skills/fairygui-dev/scripts/publish_fgui.py --package Settings --package Common

# 只刷新源包（外部修改 XML/图片后）
python .opencode/skills/fairygui-dev/scripts/publish_fgui.py --refresh-only
```

脚本通过 `UIProject/plugins/fgui-automation` 投递请求，发布 `.bytes`、图集和 C#，并核对文件头、时间戳、图集与生成代码；新包的 Binder 会幂等注册到 `FGUIBinder`。首次安装或更新插件后需重启一次 FairyGUI 编辑器；编辑器未加载插件、存在未保存文档或结果超时时，脚本会报告 blocked，不用旧产物冒充成功。

发布细节、请求协议和降级路径见 [全自动发布与刷新](references/authoring-publish.md#全自动发布与刷新默认路径)。此 skill 不授权安装工具、购买授权或提交代码。

### 4. 生成并完成 typed MVC

读取 [MVC 代码规范](references/mvc-spec.md)，依据真实组件树准备绑定 JSON。新面板使用 `bindingMode: "typed"`：

```powershell
# 默认只输出生成计划；不会改业务脚本。
python .opencode/skills/fairygui-dev/scripts/generate_mvc.py --spec Unity2DTemplate/Temp/Crafting.bindings.json
# 将已核对的三个脚本写入目标模块；任何目标已存在时拒绝覆盖。
python .opencode/skills/fairygui-dev/scripts/generate_mvc.py --spec Unity2DTemplate/Temp/Crafting.bindings.json --write
```

生成器从 `AutoGenerate/FGUI` 解析 `m_` 成员链，输出 View 的 `Typed.m_layout.m_closeBtn`、Model 的 `Changed` 事件和 Controller 的订阅/解绑骨架；骨架正文来自 `templates/mvc/`，不要在脚本里维护第二份字符串。旧面板改用 `bindingMode: "path"` 并显式提供 `type`。

已有面板直接局部编辑，不重新生成覆盖。模板提供组件绑定、初次刷新、关闭及回收骨架；随后完成真实数据、状态渲染、操作和输入，不把空 `Refresh` 当成实现完成。FairyGUI 发布生成的绑定类与业务 MVC 三个脚本是不同产物，不能相互替代。

### 5. 接入与验证

统一发布配置、框架实际读取的资源路径和 YooAsset 收集路径；按真实引用维护包依赖。

- 确认 `GameLauncher` 启动阶段调用 `FGUIBinder.BindAll()`，新包已注册；否则 `_view as UIXxxView` 为 null。
- 发布后让 Unity 重新导入 `Assets/GameAssets/UI/FGUI/`；需要编译/测试时使用本项目 [unity-cli skill](../unity-cli/SKILL.md)，编译、导入、测试和写入串行。
- 通过 `UIManager` 接入实际入口，不新增业务专用包加载器绕过框架。
- 验证实际加载、交互、适配、关闭及重复打开；测试范围按变更选择，不能把无关模块通过当成 UI 已验收。

交付说明分别列出源工程绘制、编辑器预览／发布、MVC 接入、Unity 编译／交互的实际状态，并提供源组件、脚本和证据路径。缺少其中一阶段时如实说明，继续完成其余已授权工作。
