# Unity3DTemplate 操作规程

## 查询与预检

所有命令从仓库根目录（包含 `.opencode/` 的目录）运行，也可绝对路径调用入口。默认 Unity 工程由 `.opencode/workflow.json` 的 `project` 字段确定，显式选择使用 `--project <工程路径>`（放在子命令前）。

```powershell
python .opencode/scripts/workflow.py doctor
python .opencode/scripts/workflow.py check
python .opencode/scripts/workflow.py unity list
python .opencode/scripts/workflow.py unity query list_open_scenes
python .opencode/scripts/workflow.py unity query get_player_settings
```

查询参数通过 JSON 文件传入：

```powershell
python .opencode/scripts/workflow.py unity query list_tests --params-file request.json
```

例如 `request.json` 内容为 `{"mode":"editor"}`。入口使用本工程 `Library/Pipeline/.unity-pipeline-port`，请求固定发往 `127.0.0.1`，拒绝代理和重定向，不保存鉴权令牌。
系统安装的旧 Hub CLI 不参与该工作流；无需复制或下载 `Tools/unity.exe`。

## 验证范围

`.opencode/workflow.json` 声明 `Unity3DTemplate.sln` 和分模式冒烟测试：

- EditMode：`GameLogic.Core.Tests`。
- PlayMode：`GameScripts.Framework.PlayMode.Tests`。

```powershell
python .opencode/scripts/workflow.py verify --profile docs
python .opencode/scripts/workflow.py verify --profile code
python .opencode/scripts/workflow.py verify --profile unity
python .opencode/scripts/workflow.py verify --profile unity --test-mode editor --test-filter GameScripts.Input.Tests --filter-type assembly
python .opencode/scripts/workflow.py verify --profile unity --test-mode playmode --test-filter GameScripts.Framework.PlayMode.Tests --filter-type assembly
python .opencode/scripts/workflow.py report --run <run-directory>
```

`docs` 检查维护文件、相对链接、工作流入口语法、技能测试及 Python 回归；`code` 另执行解决方案构建；`unity` 执行 Editor 编译和选定测试；`full` 合并三者。
默认测试是冒烟范围，不代表全部业务测试。其他业务测试位于 `Assets/GameScripts/Tests/`，可按程序集、测试名或分类选择。
编译和测试会使用当前 Editor；不要与其他编译、导入或测试并发。PlayMode 测试会进入并退出运行状态。

重复 `--asset Assets/...` 可读取指定资源的导入元数据；未指定时该阶段 skipped，不能声称已验收资源或视觉。
结果保存在 `.opencode/runs/<run-id>/report.json` 和 `report.md`；退出码约定 `0=passed`、`1=failed`、`2=blocked`。
运行中断或缺少执行证据不能提升为通过。

## 截图证据

```powershell
python .opencode/scripts/workflow.py unity screenshot --play                       # 当前状态（通常是主菜单）
python .opencode/scripts/workflow.py unity screenshot --play --world               # 进入示例场景后截图
python .opencode/scripts/workflow.py unity screenshot --play --panel Template      # 打开模板面板后截图
python .opencode/scripts/workflow.py unity screenshot --view both --width 1920 --height 1080
```

- `--world`：通过工程内校验驱动进入示例场景 `Demo`（3D 立方体阵列），截到的是运行时内容而不是主菜单。
- `--panel <名称>`：进入示例场景后打开目标面板。优先走 `ValidationScenarioDriver.CustomOpeners`（如 `Template` / `Demo` 注入示例数据）；未登记时自动查找继承 `BaseView` 的 `<名称>` 或 `<名称>View`（如 `Settings`、`Mod` 或新增业务面板）并调用 `UIManager.OpenViewSync` 打开。
- `--seed`：可选场景种子，透传给校验场景驱动（当前示例场景忽略，留给接入业务的工程扩展）。
- 截图为**所有启用相机按 depth 合成**的画面（场景 + FairyGUI 界面），项目命令为 `capture_game_screen`；Overlay 相机由 Base 相机的 stack 渲染，不单独再画。Unity 不在前台也能截。
- 输出默认在本次运行目录 `screenshots/`；纯色截图判为不可用（`--allow-uniform` 可豁免）。
- 需要内嵌到回复时：`python .opencode/scripts/chat_visual.py <png> --title "..."`，把打印的 `::orca-visual{...}` 行原样放进回复（仅 Orca 聊天，图片以 data URL 内嵌）。
- 场景驱动是工程内的编辑器工具（`Assets/GameScripts/Editor/Validation/`）：工作流进入 PlayMode 前写 `.opencode/runs/screenshot-scenario.json`，驱动进入 `DemoNode` 后写 `screenshot-scenario-status.json`，请求只消费一次；手动 Play 不受影响。
- 进 Play 前会自动打开 `.opencode/workflow.json` 的 `bootstrapScene`（`Boot.unity`），避免从空场景启动。
- `--play` 在 Editor 停着时进入 PlayMode，结束后默认退出；已在运行时 `--keep-playing` 可保留。进/出 PlayMode 的域重载会自动重连，编译错误会直接报 `error CS`。
- 截图是视觉证据，不代替人工操作验收；ScreenSpaceOverlay UGUI、输入和触摸仍需实际运行确认。

## 按需 AI 试玩原语（可选）

仅在需要交互式试玩验收时按需调用，不纳入默认 `check` / `verify`：

```powershell
# 1. 进入 PlayMode 并保持运行，查看初始画面与状态
python .opencode/scripts/workflow.py unity screenshot --play --keep-playing
python .opencode/scripts/workflow.py unity query get_game_state

# 2. 按 FGUI 节点名/路径/按钮文字点击，或发送虚拟键鼠/调速
python .opencode/scripts/workflow.py unity playtest click_ui --target startBtn --wait 0.5 --screenshot
python .opencode/scripts/workflow.py unity playtest key --key d --wait 0.3
python .opencode/scripts/workflow.py unity playtest key --key d --release --screenshot
python .opencode/scripts/workflow.py unity playtest time_scale --value 0
```

- `get_game_state`（只读）：返回当前场景、`GameFlow` 节点、主相机与可见 FairyGUI 控件列表（路径、类型、文字、屏幕坐标）。
- `playtest <action>`：支持 `click_ui`、`key`、`mouse_click`、`mouse_scroll`、`time_scale`、`open_panel`，仅在 PlayMode 生效，不修改磁盘上的场景/资源资产。

## 预览、授权和写入

```powershell
python .opencode/scripts/workflow.py unity preview build --params-file request.json
python .opencode/scripts/workflow.py approve --plan <preview.json> --by <approver> --reason <confirmation-reference> --high-risk
python .opencode/scripts/workflow.py unity apply --plan <preview.json> --approval <approval.json>
```

写入目录包括 `build`、`delete_asset`、`set_player_settings`、`set_build_settings`；先核对实时命令参数。
先展示 preview 并核对实际授权，再记录 approve；没有明确用户授权不能自行批准。
审批绑定工程、命令、参数、输入、工作树和有效期，apply 前重新检查预览，一次审批只允许一次尝试；超时或失败后先检查状态，不能自动重放。
审批记录不提供密码学签名；需要本地 Git 工作树才能绑定改动。运行证据和 Python 缓存已加入忽略规则，不影响审批指纹。

部分设置命令会调用全局 `AssetDatabase.SaveAssets`；存在未处理的用户脏资源时，应先说明潜在保存范围并核对授权。
FairyGUI 发布与 Luban 导表不在此入口内；分别使用本工程的 `fairygui-dev` 与 `luban-dev` 技能。

## 故障与图像证据

- 缺少端口文件、鉴权失效或工程不匹配：报告 blocked，检查指定工程及 Pipeline Server，不启动其他项目。
- 域重载：每次轮询重读描述文件，只对只读观察有限时重试，不重复发送起始命令。
- 测试先发现用例；没有匹配测试就 blocked，不能替换成无关第三方测试。
- Player 使用 `unity runtime-status --runtime-path <目录或.app>`，验证描述文件目录及返回的 buildGuid；不能代替 Editor 验证。
- 相机截图不能证明 ScreenSpaceOverlay UGUI 已渲染；设备安全区、实际操作与最终视觉仍需目标环境验收。
- 不为截图擅自修改场景、相机或窗口。
