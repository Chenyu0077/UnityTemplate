# FairyGUI 源工程绘制与发布

在制作源组件和执行发布时阅读；视觉及交互要求以项目规范和当前面板需求为准。

## 发现工程与编辑器

1. 用 `project_check.py` 检查实际源工程、目标包、发布路径和加载路径。默认从脚本所在项目定位 Unity 工程，设计工程默认为同级 UIProject；其他位置用显式参数。
2. 编辑器路径优先用 `--editor` 或 `FAIRYGUI_EDITOR_PATH`，其次查 PATH 中 `FairyGUI-Editor.exe`、`FairyEditor.exe`，最后查常见安装目录。检查找到的文件确为 FairyGUI 原生编辑器；不自动下载或升级。
3. 若已提供编辑器连接工具，先读取其能力与当前工程；若只能操作文件，先检查 `assets/<包>/package.xml` 及实际组件样本。不要因缺少编辑器连接而改用另一个 UI 框架。
4. 查询源文件时包含被忽略文件，例如 `rg --files --hidden --no-ignore <源包目录>`（未安装 rg 时用 `Get-ChildItem -Force -Recurse`）；不要把 Unity 发布目录当成设计源目录。

## 源组件制作

- 修改前读取源文件及当前引用，保留资源 ID、组件内部节点 ID、导出标记、分支与依赖；新增 ID 在对应作用域中唯一。
- 在 `package.xml` 登记新增资源，检查 `path`、`name` 与磁盘文件一致。组件引用的包、资源、字体和图片须实际存在，不能只声明名称。
- XML 的具体属性、按钮扩展、Relations、Gear、Controller、Transition 格式按同版本编辑器的保存样本制作；不凭 Unity 运行时 API 猜测源文件格式。
- 当前目标包没有可用样本时，可读取编辑器随附示例或通过真实编辑器新建最小样本，再扩展；源资料仍不足时交付结构和绑定契约，说明源绘制尚未完成，不能生成未知格式文件后宣称可编辑。
- 单个面板优先沿用包内布局组件、公共按钮与列表项；根据需求设置普通／悬停／按下／选中／禁用等页面和 Gear。只读装饰关闭触摸，列表交互区域保留命中。
- 绘制及发布前按 [命名规范](project-conventions.md#3-源工程包与命名) 检查本次新增或修改的面板、组件及节点，替换无语义的自动编号名；重命名同步组件引用、MVC 绑定 JSON 和 C# 取节点路径，保留内部 ID。
- **导出的组件会成为生成代码的强类型成员**：入口组件与需要被业务直接访问的子组件（布局层、表单、列表项、按钮）应设置“导出”；未导出的节点仍可用路径访问，但 typed 绑定无法穿过未导出的组件。
- 源组件可以由代码辅助写入，但应能在 FairyGUI 编辑器中打开、继续编辑并正常发布。固定布局和状态不能仅存在于运行时代码。
- 不覆盖编辑器内尚未保存的同一组件。先核对当前修改，保存或合并后再发布；发布脚本检测到未保存文档时会拒绝刷新，不要强制结束用户编辑器进程。

## 全自动发布与刷新（默认路径）

本机为免费版 FairyGUI-Editor 6.1.4。官方 `-batchmode` 发布路径会要求 Pro 授权并挂起进程，**不要使用**。项目通过编辑器插件调用与“发布”按钮相同的 `PublishHandler`，实现全量/选包发布、代码生成和源包刷新。

### 组成

| 路径 | 作用 |
|---|---|
| `UIProject/plugins/fgui-automation/package.json` | 插件清单 |
| `UIProject/plugins/fgui-automation/main.js` | 轮询请求、刷新源包、逐包发布、写回结果 |
| `.opencode/skills/fairygui-dev/scripts/publish_fgui.py` | 写请求、启动编辑器、等待结果、校验产物、注册 Binder |
| `UIProject/.agent/fgui-request.json` | 脚本写入的请求（运行期文件，不提交） |
| `UIProject/.agent/fgui-result.json` | 插件写回的结果（运行期文件，不提交） |
| `UIProject/.agent/fgui-plugin.json` | 插件心跳，用于确认自动化已加载 |

### 命令

从仓库根目录执行：

```powershell
# 发布全部源包 + 生成 C# + 自动刷新源包 + 校验产物 + 维护 FGUIBinder
python .opencode/skills/fairygui-dev/scripts/publish_fgui.py

# 只发布指定包（依赖包要一并指定；Common 变更时同时发布依赖它的包）
python .opencode/skills/fairygui-dev/scripts/publish_fgui.py --package Settings --package Common

# 只刷新源包，不发布（外部脚本改完 XML/图片后使用）
python .opencode/skills/fairygui-dev/scripts/publish_fgui.py --refresh-only

# 只发布定义、暂不生成代码，或保留编辑器窗口
python .opencode/skills/fairygui-dev/scripts/publish_fgui.py --desc-only --no-codegen --keep-editor
```

常用参数：`--package` 可重复；`--no-refresh` 跳过发布前刷新；`--no-register-binders` 不自动改 `FGUIBinder`；`--timeout` 控制等待秒数。编辑器路径可用 `--editor` 或 `FAIRYGUI_EDITOR_PATH`。

### 插件行为

1. 编辑器打开工程后写心跳，并每约 0.5 秒检查一次请求文件。
2. `publish` 默认先刷新**全部源包**：在**没有未保存文档**时关闭全部文档，对所有包执行 `Dispose()` + `EnsureOpen()`，让内存中的包与磁盘 XML/图片一致；随后只发布请求指定的包。
3. `publish` 同时处理 `.bytes`、图集和 C# 生成代码。生成目录与命名空间来自 `settings/Publish.json` 的 `codeGeneration`，当前为 `<Unity 工程>/Assets/GameScripts/Runtime/AutoGenerate/FGUI`、`GameScripts.Generate.FGUI`、`m_` 前缀。
4. 每个包的 `isSuccess`、是否使用图集、生成代码路径写入结果；单包失败不阻断其余包，最终结果标记失败。
5. 脚本启动的编辑器在完成后自动关闭；用户已打开的编辑器不会被关闭（请求中的 `quit` 为 false）。
6. 首次安装或更新插件后，必须重启一次 FairyGUI 编辑器；插件只在打开工程时加载。脚本检测到“编辑器在运行但没有心跳”时会明确报 blocked。

### 失败与降级

- 请求超时、插件没有心跳或存在未保存文档时，保留 `.agent/` 下的请求/结果/心跳作为证据，不用旧 `.bytes` 冒充本次成功。
- 插件确实不可用时，退回编辑器界面发布：打开 `UIProject.fairy` → 预览目标组件 → “文件 → 发布设置”核对目录与包 → 发布选定包。没有桌面控制工具时不要假装已点击发布。
- 不自动安装、升级编辑器，不绕过授权，不手写 `.bytes` 或图集。

## 发布产物校验

脚本发布后自动核对：

- 每个目标包存在 `<包名>_fui.bytes`，文件头为 `FGUI`，修改时间不早于本次请求；
- 包内有图片且声明使用图集时，存在本次生成的 `<包名>_atlas*.png`；
- 启用代码生成时，存在本次生成的 `*Binder.cs` 与 `UI*.cs`；
- 目标目录已有 `.meta` 保留，不因发布删除或重建 Unity 资源身份；
- 新包默认幂等写入 `Assets/GameScripts/Runtime/UI/Common/FGUIBinder.cs` 的 `using` 与 `BindAll()` 调用；已有注册不会重复添加。

生成代码由 `PublishHandler.SetupCodeFolder` 按包清理旧文件后再写入；组件改名或删除后若仍看到旧 `.cs`，先检查是否属于其他包或未被清理的目录，再人工确认后删除，不要盲删整个生成目录。

## Unity 侧刷新与验收

1. 发布完成后让 Unity 重新导入 `Assets/GameAssets/UI/FGUI/`；编辑器获得焦点或执行编译时会刷新 AssetDatabase。用本项目 [unity-cli](../../unity-cli/SKILL.md) 编译并运行对应测试，串行执行。
2. 编辑器使用 YooAsset `EditorSimulateMode` 时，模拟清单在进入 Play 时按收集器重建，不需要每次发布都手动构建 AssetBundle；构建 Player 时仍按正常资源包构建流程处理。
3. 确认 `GameLauncher` 启动阶段已调用 `FGUIBinder.BindAll()`，且新包已出现在其中；否则 `_view as UIXxxView` 会得到 null。
4. 核对 `UIConfig.json` 的包依赖：业务包只单向依赖 `Common`，新包按真实引用登记，避免循环依赖。
5. 分别核对源工程发布配置、`ZEngine.Config.GameAssetPaths.FGUIPath`、业务路径常量和 YooAsset 收集器。以 `BaseView` 实际读取的字段为准。
6. 校验文件名与包名：`_pkgName` 是源包名，描述文件按 `<包名>_fui` 加载；`_resName` 是该包内的入口组件名。二者不要求同名，改名需同步检查发布文件和组件绑定。
7. 实际通过 `UIManager` 打开、操作、关闭、重复打开并验证分辨率；FairyGUI 编辑器预览不能代替 Unity 运行验收。

官方依据：[发布设置与命令行发布](https://www.fairygui.com/docs/editor/publish/)。本机免费版以插件路径为准。
