---
name: unity-cli
description: 在 Unity2DTemplate 工程中查询 Unity Editor 或 Development Player 状态、检查场景与资源、执行编译和测试、截取 Game/Scene 画面作为验证证据、预览或执行已授权的构建与设置操作。只读源码定位无需连接 Editor。
---

# Unity CLI（Unity2DTemplate）

## 工程入口

从仓库根目录（包含 `.opencode/` 的目录）运行 `python .opencode/scripts/workflow.py doctor`，再用 `python .opencode/scripts/workflow.py unity list` 发现实时命令。
也可绝对路径调用；配置与运行证据分别在 `.opencode/workflow.json` 和 `.opencode/runs/`。

本工程入口使用 Python 3.11+ 标准库直接连接 Pipeline HTTP 服务。它只读取指定工程的端口文件，校验服务返回的工程路径，固定连接 IPv4 loopback，并在内存中携带令牌。
不依赖 `Tools/unity.exe` 或系统 Hub CLI，不自动安装、升级或打开其他工程。不要输出端口文件或令牌。

配置的解决方案为 `Unity2DTemplate.sln`。默认 Unity 验证只运行 Core EditMode 和 Framework PlayMode 测试；业务变更应显式选择相应测试，见[操作规程](references/operations.md)。

## 操作约束

- 编译、测试、导入和写入串行。开始操作前检查指定工程 ready；查询进度可在忙碌或 PlayMode 时执行。
- 源码通过代码编辑工具修改，不通过 Pipeline 文本写入、eval 或菜单绕过编辑规则。
- 查询采用明确白名单；未知命令需先核对包内实现和实时参数描述，不能按名字前缀推断安全性。
- 写入先 preview，展示目标、参数和影响，记录实际用户确认后 approve、apply。已有授权按会话上下文判断，审批记录不能代替授权。
- `dry_run`、`confirm` 和 Undo 的能力由具体命令决定；超时后检查实际状态，不自动重发写入。
- 测试先发现，再分别执行 EditMode/PlayMode，轮询终态并核对测试身份和数量；零执行、全部跳过或失败不能通过。
- 功能改动完成后用 `unity screenshot` 留下运行时截图：示例场景改动加 `--world`，UI 改动加 `--panel <面板名>`（如 `Template` / `Settings` 或新增 `BaseView` 面板），避免只截到主菜单；并在回复中给出 PNG 路径。截图不代替人工验收。
- 需要交互式试玩验收时，可按需使用 `unity query get_game_state` 与 `unity playtest <action>`（详见[操作规程](references/operations.md)），不纳入默认验证。
- 没有连接或必需依赖时报告 blocked；不安装工具或切换其他工程兜底。

## 权威资料

按任务阅读[包内文档](../../../Unity2DTemplate/Packages/com.unity.pipeline/Documentation~/index.md)：
连接见 `connectivity.md`、`runtime-setup.md`；写入见 `safety-and-mutations.md`、`authoring-commands.md`；编译、测试和构建见 `commands/build-and-compilation.md`；其他操作见相应 `commands/` 文档。

实时命令描述优先于旧示例。截图和资源导入信息仅是证据，不能代替视觉或功能验收。
