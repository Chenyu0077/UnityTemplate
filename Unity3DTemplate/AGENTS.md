# Unity3DTemplate 工作区约定

## 这是什么

Unity 3D 模板：保留框架（ZEngine / YooAsset / UniTask / FairyGUI / Luban / Input System）与 OpenCode 工作流，
业务只保留一个可运行的示例（`Demo` 场景 + `demo` 配表）。新项目从本仓库复制后替换示例内容即可。

2D 版本在独立仓库 `Unity2DTemplate`，差异只在渲染管线、相机与输入拾取；框架与工作流保持一致。

## 目录结构

- `Unity3DTemplate/`：Unity 2022.3.62f3 工程（`Unity3DTemplate.sln`、`Assets/`、`ProjectSettings/`），URP 3D Universal Renderer。
- `UIProject/`：FairyGUI 源工程，发布到 `Unity3DTemplate/Assets/GameAssets/UI/FGUI/`。
- `.opencode/`：技能、代理、工作流脚本与运行证据（`runs/` 不提交）。
- `.codex/`：Codex 代理镜像与项目级 MCP 配置（由 `.opencode/agents/`、`opencode.jsonc` 生成），不要手改。
- `.agents/`：Codex / Antigravity 共用的技能镜像（`.agents/skills/`）、Antigravity 子代理（`.agents/agents/`）与 MCP 配置（生成物），不要手改。
- 根 `AGENTS.md` 同时是 OpenCode、Codex 与 Antigravity 的项目规则入口。
- `Docs/`：项目说明、模块契约、FairyGUI 指南、ZEngine API。

## 框架与约定

- 业务运行时代码统一编译为 `GameLogic` 程序集；Runtime 不得无条件引用 `UnityEditor`。
- 日志优先 `ZEngine.Manager.Log.LogManager`（`GameLog` 封装），未初始化时用 `UnityEngine.Debug`。
- 新增模块在 `GameModules.RegisterAll` 登记，不新拆程序集。
- 场景：`Boot.unity` 常驻（相机、EventSystem、GameLauncher）；内容场景叠加加载（参考 `DemoNode`）。
- 启动场景 `Assets/GameAssets/Scenes/Boot.unity`；示例场景 `Assets/GameAssets/Scenes/Demo.unity`。
- UI 一律 FairyGUI：`Runtime/UI/Template/` 是唯一 MVC 参考实现，新增面板复制结构，不要改 Template。
- 配表在 `Unity3DTemplate/Assets/DataTables`（`luban.conf`、`Data/`、`gen.bat`）；生成代码顶层命名空间为 `GameScripts.AutoGenerate.Tables`，改表后跑 `gen.bat`。
- 工具链（Luban / Luban.Agent / Luban.Mcp）在 `Unity3DTemplate/Tools/`，随仓库提交（升级/重建见 [Tools/README.md](Unity3DTemplate/Tools/README.md)）。

## 工作流

技能由 `.opencode/skills/` 自动发现：`fairygui-dev`、`luban-dev`、`shader-dev`、`unity-cli`、`zengine-dev`。
代理定义在 `.opencode/agents/`，修改后运行：

```powershell
python .opencode/scripts/sync_agents.py
```

常用命令从仓库根执行：

```powershell
python .opencode/scripts/workflow.py doctor
python .opencode/scripts/workflow.py check
python .opencode/scripts/workflow.py verify --profile unity --test-mode editor
python .opencode/scripts/workflow.py verify --profile unity --test-mode playmode
python .opencode/scripts/workflow.py unity screenshot --play --panel Template
```

配置在 `.opencode/workflow.json`（含 `bootstrapScene`：进 Play 前自动打开 Boot），运行证据在 `.opencode/runs/`。

## Unity 验证

默认冒烟测试：`GameLogic.Core.Tests`（EditMode）与 `GameScripts.Framework.PlayMode.Tests`（PlayMode）。
输入相关改动还必须运行 `GameScripts.Input.Tests`。涉及 Unity 状态的操作先 `doctor` 检查 Pipeline 连接。
新增业务模块或玩法功能时，同步补充对应的 EditMode 规则单测与 PlayMode `[UnityTest]` 玩法测试（继承 `PlayModeTestBase`，涉及键鼠交互时用 `InputTestFixture` 虚拟输入验证），并用 `--test-filter` 实跑确认通过。

功能改完用截图证据说明效果：

- 世界/示例场景：`python .opencode/scripts/workflow.py unity screenshot --play --world`
- 面板：`python .opencode/scripts/workflow.py unity screenshot --play --panel <面板名>`（如 `Template` / `Settings` 或新增 `BaseView` 面板）
- 只有菜单：`python .opencode/scripts/workflow.py unity screenshot --play`
- 按需交互试玩（可选）：`unity query get_game_state` + `unity playtest <action>`（见 `unity-cli` 操作规程）

截图把启用相机合成为与屏幕一致的画面（世界 + FairyGUI），不要求 Unity 在前台；PNG 路径会写进报告。
截图不能代替人工操作验收。
