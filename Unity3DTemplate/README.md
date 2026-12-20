# Unity3DTemplate

Unity 2022.3 + URP 3D 的起步模板：保留 ZEngine / YooAsset / UniTask / FairyGUI / Luban 工具链与 OpenCode 工作流，业务只留一个可运行的 `Demo` 示例。

## 环境

- Unity **2022.3.62f3**（URP 14）
- Python **3.11+**（`workflow.py` 只用标准库）
- .NET SDK（`dotnet build` 与 Luban）
- Unity Editor 打开工程后启用 `com.unity.pipeline` 服务（`Library/Pipeline/.unity-pipeline-port`）

## 快速开始

```powershell
# 1. 打开工程
#    Unity3DTemplate/  (Unity Hub -> Add project)

# 2. 首次初始化（幂等）：URP 3D 管线、Boot/Demo 场景、构建列表、解决方案
#    菜单：ZEngineTools/初始化 3D 模板

# 3. 配表（可选，示例表已生成，Tools/ 下 Luban 工具链已随仓库提交）
cd Unity3DTemplate/Assets/DataTables
./gen.bat

# 4. 工作流自检
python .opencode/scripts/workflow.py doctor
python .opencode/scripts/workflow.py check
```

进入 Play：`Boot` → 主菜单「进入游戏」→ 叠加加载 `Demo` 场景 → WASD 平移、滚轮缩放、左键立方体打开模板面板。

## 从模板派生新项目

复制仓库后先统一工程身份，再开始写业务：

```powershell
# 预览会改动哪些文件
python .opencode/scripts/rename_project.py --name MyGame --company MyCompany --dry-run

# 执行：重命名 Unity 目录与 .sln，更新 workflow.json / MCP 路径 / agent 与 skill 描述 /
# 文档链接 / UIProject 发布路径 / ProjectSettings 应用标识，并同步 agents 镜像、跑 workflow check
python .opencode/scripts/rename_project.py --name MyGame --company MyCompany
```

`--bundle-id com.acme.mygame` 可显式指定应用包名；`--skip-check` 只改文件不跑自检。
脚本只改维护文件，不碰 `Plugins/`、`Packages/`、`Tools/`、`Library/` 与 `.git/`。

## 目录

```text
Unity3DTemplate/        Unity 工程（Assets / Packages / ProjectSettings）
UIProject/              FairyGUI 源工程（发布到 Assets/GameAssets/UI/FGUI）
.opencode/              技能、代理、workflow.py、运行证据 runs/
.codex/                 Codex：代理镜像与项目级 MCP 配置（生成）
.agents/                Codex / Antigravity：技能镜像、Antigravity 子代理与 MCP 配置（生成）
Docs/                   项目说明、模块契约、FairyGUI 指南、ZEngine API
```

## Codex / Antigravity 适配

- 规则：根目录 `AGENTS.md` 为三者共用（Antigravity 自动加载，Codex/OpenCode 原生读取）。
- 技能：`.agents/skills/` 是 open-standard 技能镜像，Codex 与 Antigravity 都读取；源在 `.opencode/skills/`。
- Codex：`.codex/agents/*.toml` 自定义子代理；`.codex/config.toml` 项目级 MCP（首次打开项目需信任）。
- Antigravity：`.agents/agents/*.md` 自定义子代理；`.agents/mcp_config.json` 工作区 MCP。
- 以上全部由 `python .opencode/scripts/sync_agents.py` 从 `.opencode/` 生成；修改源后运行一次即可，`workflow.py check` 会校验镜像。

## 验证

```powershell
python .opencode/scripts/workflow.py verify --profile unity --test-mode editor
python .opencode/scripts/workflow.py verify --profile unity --test-mode playmode
python .opencode/scripts/workflow.py unity screenshot --play --world
```

3D 场景截图用 `--world`；面板截图用 `--panel Template`。

2D 版本是同构的兄弟仓库 `Unity2DTemplate`（差异只在渲染管线、相机与输入拾取）。
