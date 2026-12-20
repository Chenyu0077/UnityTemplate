# UnityTemplate

基于 **Unity 2022.3.62f3 + URP** 的 2D / 3D 游戏工程双模板仓库，内置 **ZEngine、YooAsset、FairyGUI、Luban、UniTask、BqLog、DOTween、MessagePack、Steamworks.NET** 与完整的跨客户端 AI 自动化开发工作流（OpenCode / Codex / Antigravity）。

## 目录结构

| 子目录 | 渲染管线 | 说明与入口 |
|---|---|---|
| [`Unity2DTemplate/`](Unity2DTemplate/README.md) | URP 2D Renderer | 2D 游戏标准模板（[AI 工作流指南](Unity2DTemplate/Docs/04-指南/AI工作流指南.md) · [测试与验收指南](Unity2DTemplate/Docs/04-指南/测试与验收指南.md)） |
| [`Unity3DTemplate/`](Unity3DTemplate/README.md) | URP 3D Renderer | 3D 游戏标准模板（[AI 工作流指南](Unity3DTemplate/Docs/04-指南/AI工作流指南.md) · [测试与验收指南](Unity3DTemplate/Docs/04-指南/测试与验收指南.md)） |

## 特性亮点

- **开箱即用的工具链**：各模板均随仓库内置 `Tools/Luban`、`Tools/Luban.Agent`、`Tools/Luban.Mcp` 与本地嵌入式 `Packages/com.unity.pipeline`，拉取即可用。
- **跨客户端 AI 工作流**：`.opencode/` 为唯一手改源，通过 `sync_agents.py` 自动同步 `.codex/` 与 `.agents/` 镜像；支持 `verify --profile code / unity / full`、离屏合成截图与按需 `playtest` 试玩闭环。
- **零侵入派生新项目**：各模板均内置 `.opencode/scripts/rename_project.py`，可一键完成目录、`.sln`/`.slnx`、包名/公司名、FairyGUI 发布路径与 AI 配置重命名。

## 快速开始（从模板派生新项目）

1. 复制 `Unity2DTemplate/` 或 `Unity3DTemplate/` 到你的新项目目录（或直接使用全局 `new-unity-project` Skill 自动创建）；
2. 在新项目根目录执行初始化与一键重命名：
   ```powershell
   git init
   python .opencode/scripts/rename_project.py --name MyGame --company MyCompany
   ```
3. 使用 **Unity 2022.3.62f3** 在 Unity Hub 打开 `<MyGame>/<MyGame>`，即可运行首次验证：
   ```powershell
   python .opencode/scripts/workflow.py doctor
   python .opencode/scripts/workflow.py verify --profile full
   ```
