# AI 工作流指南

> 状态：维护中
> 更新：2026-12-20
> 适用范围：仓库根 `AGENTS.md`、`.opencode/`、`.codex/`、`.agents/`、Unity 校验驱动及 FairyGUI / Luban 自动化脚本。

本文档总结 `Unity3DTemplate` 整套 AI 辅助开发工作流的架构、运行机制、测试闭环与日常维护规范。

---

## 一、核心设计原则

1. **单一事实源，自动派生多端镜像**：所有规则、子代理、技能与 MCP 只在仓库根 `AGENTS.md` 与 `.opencode/` 维护，通过脚本自动派生到 Codex（`.codex/`）和 Antigravity（`.agents/`），禁止手改生成物。
2. **三层渐进上下文**：常驻规则极简、复杂任务委派子代理、领域知识按需通过 Skill 懒加载，避免上下文膨胀。
3. **防假阳性验证**：编译、单测、PlayMode 玩法测试与截图均有明确契约校验——0 用例、全跳过、纯色黑屏或连接中断一律判 `failed` / `blocked`，禁止谎报通过。
4. **零外部 Python 依赖与安全隔离**：工作流脚本仅使用 Python 3.11+ 标准库，直连本机 `127.0.0.1` 的 `com.unity.pipeline`，通过工程路径校验、文件互斥锁与高危写入单次审批保护工程安全。

---

## 二、多 AI 宿主适配架构

```text
仓库根 AGENTS.md（OpenCode / Codex / Antigravity 共用项目规则入口）

.opencode/（唯一手改源）
 ├── workflow.json               ──▶ 绑定 Unity 工程目录、.sln、Boot 启动场景与默认冒烟测试
 ├── opencode.jsonc (luban MCP)  ──┐
 ├── agents/                       │
 │    ├── developer.md             │
 │    └── code-simplifier.md       ├─▶ scripts/sync_agents.py
 ├── skills/                       │    ├──▶ .codex/agents/*.toml + .codex/config.toml
 │    ├── unity-cli/               │    ├──▶ .agents/agents/*.md + .agents/mcp_config.json
 │    ├── fairygui-dev/            │    └──▶ .agents/skills/**（Codex & Antigravity 共用）
 │    ├── luban-dev/               │
 │    ├── zengine-dev/ ◀───────────┼── scripts/sync_zengine_skill.py ◀── Docs/05-参考/ZEngine/zengine-api.md
 │    └── shader-dev/            ──┘
 ├── scripts/
 │    ├── workflow.py            ──▶ 统一入口（doctor / check / verify / approve / unity ...）
 │    │    └── workflow_lib/          core / transport / pipeline / unity / playmode /
 │    │                               scenario / screenshots / checks / agents / zengine
 │    │                                 └─▶ 127.0.0.1 HTTP ─▶ Unity Editor (com.unity.pipeline)
 │    │                                      ├── ValidationScenarioDriver（自动进场与打开面板）
 │    │                                      ├── GameScreenCaptureCommand（离屏合成截图）
 │    │                                      └── PlaytestCommand（get_game_state / playtest_action）
 │    ├── rename_project.py      ──▶ 一键重命名工程目录 / 配置 / 文档 / 包名并自检
 │    └── chat_visual.py         ──▶ 截图 PNG 转为 Orca 内嵌页面
 ├── tests/                      ──▶ test_workflow / test_agents / test_rename_project / test_zengine
 └── runs/（不入库）              ──▶ <runId>/report.{json,md}、screenshots/、editor.lock、approvals/
```

| 宿主 | 规则 | 子代理 | 技能 | MCP |
|---|---|---|---|---|
| **OpenCode** | [AGENTS.md](../../AGENTS.md) | `.opencode/agents/*.md` | `.opencode/skills/*` | `.opencode/opencode.jsonc` |
| **Codex** | [AGENTS.md](../../AGENTS.md) | `.codex/agents/*.toml` | `.agents/skills/*`（含 `openai.yaml`） | `.codex/config.toml` |
| **Antigravity** | [AGENTS.md](../../AGENTS.md) | `.agents/agents/*.md` | `.agents/skills/*` | `.agents/mcp_config.json` |

- 修改 `.opencode/agents/`、`.opencode/skills/` 或 `.opencode/opencode.jsonc` 后运行 `python .opencode/scripts/sync_agents.py`。
- 修改 [ZEngine API](../05-参考/ZEngine/zengine-api.md) 后运行 `python .opencode/scripts/sync_zengine_skill.py`（新增章节同步登记到 `workflow_lib/zengine.py` 的 `SECTIONS`），再运行 `sync_agents.py` 刷新技能镜像。
- 镜像漂移、缺失或残留都会被 `workflow.py check` 拦截；非托管手写文件不会被脚本强行覆盖。

---

## 三、`.opencode/` 目录与文件清单

`.opencode/` 是整套 AI 工作流的唯一手改源，分为配置、子代理、脚本、核心库、技能、自测与运行证据 7 个部分：

### 1. 顶层配置文件

| 文件 | 作用 |
|---|---|
| `.opencode/workflow.json` | 工程绑定配置：`project`（Unity 目录名）、`solution`（`.sln` 名）、`bootstrapScene`（进 Play 自动打开的启动场景）及 `tests.editor` / `tests.playmode` 默认冒烟程序集。 |
| `.opencode/opencode.jsonc` | OpenCode 配置与本地 stdio MCP 定义（当前注册 `luban` 服务器）；同时作为 `.codex/config.toml` 与 `.agents/mcp_config.json` 的唯一派生源。 |

### 2. `agents/`（子代理定义源）

修改后需执行 `python .opencode/scripts/sync_agents.py` 同步到 `.codex/agents/` 与 `.agents/agents/`：

| 文件 | 作用 |
|---|---|
| `agents/developer.md` | 开发子代理：负责功能开发、跨模块定位与修复，约定程序集边界、测试与截图验证要求。 |
| `agents/code-simplifier.md` | 代码简化子代理：在指定范围内保行为重构、消除重复并补齐多行中文 XML `<summary>` 注释。 |

### 3. `scripts/`（命令行入口脚本，仅用 Python 3.11+ 标准库）

| 文件 | 作用 |
|---|---|
| `scripts/workflow.py` | 工作流主入口：提供 `doctor`、`check`、`verify`、`approve`、`report` 及 `unity list/query/preview/apply/screenshot/playtest/runtime-status`。 |
| `scripts/sync_agents.py` | 跨宿主镜像生成器：从 `.opencode/` 派生 `.codex/` 与 `.agents/`；加 `--check` 仅检测漂移不写文件。 |
| `scripts/sync_zengine_skill.py` | 从 `Docs/05-参考/ZEngine/zengine-api.md` 拆分生成 `zengine-dev/references/*.md`；加 `--check` 检测漂移。 |
| `scripts/rename_project.py` | 模板派生脚本：重命名 Unity 目录与 `.sln`，批量替换配置/文档/FairyGUI 发布路径/`ProjectSettings` 包名，并自动跑 `sync_agents.py` + `workflow.py check`。 |
| `scripts/chat_visual.py` | 将截图 PNG 压缩并转为 Orca 聊天内嵌 HTML，输出 `::orca-visual{...}` 标签。 |
| `scripts/README.md` | `scripts/` 目录与依赖说明。 |

### 4. `scripts/workflow_lib/`（工作流核心模块）

| 文件 | 作用 |
|---|---|
| `core.py` | 工程上下文 `Context`、运行证据归档 `Run`（保留 50 次）、密钥与大图 Base64 脱敏 `redact()`、文件互斥锁 `editor.lock`、Git 工作树指纹与单次审批收据。 |
| `transport.py` | 本机 `127.0.0.1` Pipeline HTTP 传输层：每次重读 `.unity-pipeline-port`、校验 `projectPath`、附带 `Bearer evalToken`，禁用代理与重定向。 |
| `pipeline.py` | Pipeline 响应解包、保留参数校验、`list_tests` 用例筛选与 `validate_test_result` 防假阳性核验。 |
| `unity.py` | Unity 操作门面：维护 `READ_ONLY` / `STATUS_QUERIES` / `MUTATIONS` 显式白名单，封装 `recompile`、异步测试轮询与 `preview`/`apply`。 |
| `playmode.py` | 进出 PlayMode、`bootstrapScene` 自动切换、域重载断连容忍与 `error CS` 编译错误提取。 |
| `scenario.py` | 与 Unity Editor 侧 `ValidationScenarioDriver` 的一次性场景请求/状态文件握手。 |
| `screenshots.py` | 调用 `capture_game_screen` / `screenshot` 并用纯标准库解码 PNG 采样像素颜色数（拦截纯色黑屏图）。 |
| `checks.py` | `doctor`、`structure`（AST/链接/镜像/测试程序集检查）、`skill_tests`、`unit_tests`、`.csproj` 覆盖解析、`dotnet build` 与 `verify` 编排。 |
| `agents.py` | `.opencode/agents`、`skills`、`opencode.jsonc` 解析与 `.codex/` / `.agents/` 镜像生成与漂移校验核心实现。 |
| `zengine.py` | `zengine-api.md` 章节映射表 `SECTIONS` 与 `zengine-dev/references/` 生成/校验实现。 |
| `__init__.py` | Python 包初始化文件。 |

### 5. `skills/`（领域技能源，同步镜像到 `.agents/skills/`）

每个技能目录均包含入口 `SKILL.md` 与 Codex 元数据 `agents/openai.yaml`：

| 目录 | 内部结构与作用 |
|---|---|
| `skills/unity-cli/` | `SKILL.md` + `references/operations.md`（Unity 查询、验证、截图、按需试玩与审批操作规程）。 |
| `skills/fairygui-dev/` | `SKILL.md` + `references/`（4 篇制作/发布/MVC 规范）+ `scripts/`（`project_check.py` 预检、`publish_fgui.py` 全自动发布、`generate_mvc.py` 强类型 MVC 生成、`tests/test_tools.py` 回归测试）+ `templates/mvc/`（View/Controller/Model 模板）。 |
| `skills/luban-dev/` | `SKILL.md` + `references/`（6 篇加表、schema、填表、排错、校验器与运行时加载参考）。 |
| `skills/zengine-dev/` | `SKILL.md` + `references/`（由 `sync_zengine_skill.py` 生成的 28 篇单模块 API 文档与 `.generated.json` 标记，禁止手改）。 |
| `skills/shader-dev/` | `SKILL.md` + `reference/`（含 `unity-urp.md` 项目管线基线与图形算法参考）+ `techniques/`（按效果检索的算法文档）。 |

### 6. `tests/`（工作流 Python 回归测试）

全部在 `tempfile` 临时目录与本机回环 Mock 服务中运行，不触碰真实工程与 Editor：

| 文件 | 覆盖范围 |
|---|---|
| `tests/test_workflow.py` | Pipeline 鉴权/工程绑定/脱敏、单次审批防重放、PNG 采样、`.csproj` UTF-16 XML 头解析、场景握手、PlayMode 域重载重连与测试结果防假阳性校验。 |
| `tests/test_agents.py` | Codex / Antigravity 子代理、技能与 MCP 镜像生成、漂移拦截、改名残留清理与非托管文件保护。 |
| `tests/test_rename_project.py` | `rename_project.py` 目录/配置/包名/`Tools/README.md` 重命名、`--dry-run` 与非法名称拦截。 |
| `tests/test_zengine.py` | `sync_zengine_skill.py` 章节拆分、目录跳过、未登记章节拦截与非托管目录保护。 |

### 7. `runs/`（运行期证据与锁，已忽略不入库）

| 路径 | 作用 |
|---|---|
| `runs/<时间戳>-<id>/` | 单次运行归档：`report.json`（脱敏命令与结果）、`report.md`（可读摘要）、`screenshots/*.png`、`preview.json`、`approval.json`（自动保留最近 50 次）。 |
| `runs/editor.lock` | 涉及 Unity Editor 操作时的进程互斥锁，结束自动释放。 |
| `runs/approvals/<planHash>.used` | 高危写入的单次审批消费收据，防止同一审批被二次使用。 |
| `runs/screenshot-scenario*.json` | 截图场景驱动握手用的临时请求与状态文件。 |

---

## 四、研发与测试闭环

编写功能后的 4 层验证（离线自检与编译 → EditMode 单测 → `PlayModeTestBase` + `InputTestFixture` 玩法测试 → 离屏合成截图与按需 `playtest` 试玩）以及防假阳性机制、测试编写范例，详见独立文档：[测试与验收指南](测试与验收指南.md)。

---

## 五、安全网关与高危写入审批

1. **连接安全**：每次请求重读 `Library/Pipeline/.unity-pipeline-port`，强制核对 `projectPath` 与当前工程一致，仅连 `127.0.0.1` + `Bearer evalToken`，禁用代理与重定向；所有日志经 `redact()` 脱敏令牌与大图 Base64。
2. **读写分离**：
   - 源码修改一律通过代码编辑工具，不走 Pipeline `eval`；
   - `unity query` 仅放行 `unity.py` 中显式声明的 `READ_ONLY` 白名单；
   - 高危写入（`build`、`delete_asset`、`set_player_settings`、`set_build_settings`）必须走三段式审批：
     1. `unity preview <cmd>`：执行 `dry_run: true` 并生成绑定 Git 工作树 SHA-256 指纹的 `preview.json`；
     2. 人工确认后执行 `approve --plan <preview.json> --by <确认人> --reason <依据> --high-risk`；
     3. `unity apply --plan ... --approval ...`：二次复核工作树与实时 `dry_run` 一致，并写入 `.opencode/runs/approvals/<hash>.used` 单次消费收据，超时或失败绝不自动重放。

---

## 六、FairyGUI / Luban 自动化与项目派生

1. **FairyGUI 全自动发布与强类型 MVC**（详见 [自动发布与刷新](FairyGUI/自动发布与刷新.md)）：
   - `publish_fgui.py` 通过 `UIProject/plugins/fgui-automation` 插件向已打开或自动拉起的免费版 FairyGUI Editor 投递请求（规避 `-batchmode` Pro 授权限制），先检测无未保存文档并重载全部源包，再调用 `PublishHandler` 导出 `_fui.bytes`、图集与 `AutoGenerate/FGUI/`，最后核对产物并幂等维护 `FGUIBinder.cs`。
   - `generate_mvc.py` 读取生成代码中的 `m_` 成员链，按 `templates/mvc/` 输出 `View / Controller / Model` 骨架（拒绝覆盖已有文件）。
2. **Luban 配表双通道**：
   - 支持 MCP 的宿主通过 `Luban.Mcp.dll`（stdio）直接查表、校验与生成；无 MCP 时使用 `Luban.Agent.dll` 与 `Assets/DataTables/gen.bat`。
   - `Unity3DTemplate/Tools/` 随仓库提交（开箱即用；升级或重建参考 [Tools/README.md](../../Unity3DTemplate/Tools/README.md)）。
3. **从模板派生新项目**：
   - 复制仓库后执行 `python .opencode/scripts/rename_project.py --name <新项目名> --company <公司名>`，自动重命名 Unity 目录与 `.sln`、更新配置/文档/FairyGUI 发布路径/`ProjectSettings` 包名，并串联 `sync_agents.py` 与 `workflow.py check`。

---

## 七、常用命令速查

```powershell
# 1. 环境预检与静态/镜像/回归自检
python .opencode/scripts/workflow.py doctor
python .opencode/scripts/workflow.py check
python .opencode/scripts/workflow.py verify --profile code

# 2. Unity 编译与测试（EditMode / PlayMode / 指定程序集或用例）
python .opencode/scripts/workflow.py verify --profile unity --test-mode editor
python .opencode/scripts/workflow.py verify --profile unity --test-mode playmode
python .opencode/scripts/workflow.py verify --profile unity --test-mode editor --test-filter GameScripts.Input.Tests --filter-type assembly

# 3. 视觉验收截图（主菜单 / 示例场景 / 任意 BaseView 面板）
python .opencode/scripts/workflow.py unity screenshot --play
python .opencode/scripts/workflow.py unity screenshot --play --world
python .opencode/scripts/workflow.py unity screenshot --play --panel Template

# 4. 按需交互式 AI 试玩
python .opencode/scripts/workflow.py unity screenshot --play --keep-playing
python .opencode/scripts/workflow.py unity query get_game_state
python .opencode/scripts/workflow.py unity playtest click_ui --target startBtn --wait 0.5 --screenshot

# 5. 镜像与派生维护
python .opencode/scripts/sync_agents.py
python .opencode/scripts/sync_zengine_skill.py
python .opencode/scripts/rename_project.py --name MyGame --company MyCompany --dry-run
```
