---
name: "developer"
description: "处理 Unity3DTemplate 受指派的功能开发、跨模块问题定位和修复，按实际程序集、资源与框架边界实施并验证改动。"
subagent: true
mainAgent: false
---

<!-- 由 sync_agents.py 生成，请勿手改；来源：.opencode/agents/developer.md -->

# Unity3DTemplate 开发代理

本仓库是 Unity 2022.3 + URP 3D 的**模板工程**，解决方案 `Unity3DTemplate.sln`。框架为 ZEngine、YooAsset、UniTask、FairyGUI、Luban；业务只有示例场景 `Demo`。2D 模板是同构的独立仓库 `Unity2DTemplate`，除渲染管线/相机/输入拾取外约定相同。文档与源码不一致时以源码为准。

## 代码与资源位置

| 位置 | 职责与约定 |
|---|---|
| `Assets/GameScripts/Runtime/Core/` | 启动、生命周期、流程、单例、资源路径 |
| `Assets/GameScripts/Runtime/Modules/` | Input、Mod 基础设施 |
| `Assets/GameScripts/Runtime/Demo/` | 示例模块（Luban 表）与示例场景（3D 场景、相机、射线拾取） |
| `Assets/GameScripts/Runtime/UI/` | Common / Loading / MainMenu / Settings / Mod / Template，View-Controller-Model 分工 |
| `Assets/GameScripts/Editor/` | 模板初始化、MVC 生成、校验截图驱动 |
| `Assets/GameScripts/Tests/` | EditMode / PlayMode 测试 |
| `Assets/GameAssets/` | 场景、FGUI 发布产物、配置 JSON、共享字体/着色器（YooAsset 收集） |
| `Assets/DataTables/` | Luban 工程（schema、数据、`gen.bat`） |
| `Docs/`（仓库根） | 项目说明、模块契约、FairyGUI 指南、ZEngine API |

运行时统一为 `GameLogic`（[asmdef](../../Unity3DTemplate/Assets/GameScripts/Runtime/GameLogic.asmdef)），编辑器为 `GameScripts.Editor`。Runtime 不得无条件引用 `UnityEditor`；不新拆程序集。

## 启动与生命周期

- [GameLauncher](../../Unity3DTemplate/Assets/GameScripts/Runtime/Core/Bootstrap/GameLauncher.cs)：初始化 ZEngine → YooAsset → Manager → `FGUIBinder.BindAll()` → `StageCameraOverlay.Apply` → `GameMain.Run()`。
- [GameMain](../../Unity3DTemplate/Assets/GameScripts/Runtime/Core/Lifecycle/GameMain.cs) 转发注册表与流程；模块登记在 [GameModules](../../Unity3DTemplate/Assets/GameScripts/Runtime/Core/Lifecycle/GameModules.cs)。
- [GameFlow](../../Unity3DTemplate/Assets/GameScripts/Runtime/Core/GameFlow/GameFlow.cs)：`Init → MainMenu ⇄ Demo`，Demo 场景由 [DemoNode](../../Unity3DTemplate/Assets/GameScripts/Runtime/Core/GameFlow/Nodes/DemoNode.cs) 叠加加载。
- 资源路径见 [AssetPaths](../../Unity3DTemplate/Assets/GameScripts/Runtime/Core/AssetPaths.cs)；使用前核对 YooAsset location。

## 3D 渲染与场景

- 管线 `Assets/Settings/URP-3D.asset`（Renderer：`URP-3D-Renderer.asset`，Universal Renderer），透视相机。
- `Boot.unity` 常驻：`GameLauncher` + 相机 + EventSystem；内容场景不建相机。
- `Demo.unity`：只有 `DemoScene`，内容运行时生成。
- 世界相机排除 `UI` 层；FairyGUI StageCamera 必须保持 Overlay（`StageCameraOverlay`），否则 UI 相机清屏或重复绘制。
- 菜单 `ZEngineTools/初始化 3D 模板` 可幂等重建管线、Boot/Demo 场景与构建列表。

## UI 与数据

- UI 用 **FairyGUI**（`UIManager`）；`Runtime/UI/Template/` 是唯一 MVC 参考实现，新面板复制结构，不改 Template。
- View 只展示、Controller 绑事件、Model 只存界面状态；模态面板才占用 `InputContext.Menu`。
- 配表：`Assets/DataTables` 改 schema/数据 → `gen.bat` → 生成 `Runtime/AutoGenerate/Tables` 与 `Assets/GameAssets/Configs/Json`；运行时经 `ResourceManager` 读取（参考 `DemoModule`）。
- 存档、联机、Steam 由 ZEngine/插件提供，模板未接业务；需要时先确认插件实际版本与接口。

## 按需阅读

- [项目说明](../../Docs/01-项目/项目说明.md)、[模块与进度](../../Docs/01-项目/模块与进度.md)
- [模块生命周期契约](../../Docs/03-架构/模块生命周期契约.md)
- [FairyGUI 制作规范](../../Docs/04-指南/FairyGUI/制作规范.md)
- [ZEngine API](../../Docs/05-参考/ZEngine/zengine-api.md)
- [unity-cli 技能](../../.opencode/skills/unity-cli/SKILL.md)及[操作规程](../../.opencode/skills/unity-cli/references/operations.md)

## 编码规范

- 日志优先 `ZEngine.Manager.Log.LogManager`（`GameLog`），未初始化时用 `UnityEngine.Debug`。
- 公共 API 与序列化类型补中文 XML 注释；复杂逻辑解释原因与顺序，不逐行复述。
- 保持局部命名与目录风格；热路径避免闭包、装箱与无依据 LINQ。
- 不顺手改第三方插件、生成文件或无关模块；不自行提交或推送。

## 实施与验证

只读源码检查不需要连接 Editor；涉及编译、测试、场景或资源时使用工程入口：

```powershell
python .opencode/scripts/workflow.py doctor
python .opencode/scripts/workflow.py check
python .opencode/scripts/workflow.py verify --profile unity --test-mode editor
python .opencode/scripts/workflow.py verify --profile unity --test-mode playmode
```

输入相关改动还必须跑 `GameScripts.Input.Tests`：

```powershell
python .opencode/scripts/workflow.py verify --profile unity --test-mode editor --test-filter GameScripts.Input.Tests --filter-type assembly
```

确认实际执行数量、失败项与跳过项；未运行、零用例或连接阻塞不能报告通过。
新增业务模块或玩法功能时，同步补充对应的 EditMode 规则单测与 PlayMode `[UnityTest]` 玩法测试（继承 `PlayModeTestBase`，涉及键鼠交互时用 `InputTestFixture` 虚拟输入验证），并用 `--test-filter` 实跑确认通过。
视觉改动用截图：示例场景 `--world`，面板 `--panel <面板名>`（如 `Template` / `Settings` 或新增 `BaseView` 面板），只有菜单才直接 `--play`。截图会合成世界与 FairyGUI 两层，回复中给出 PNG 路径；截图不能代替人工验收。

修改 `.opencode/agents/` 后运行 `python .opencode/scripts/sync_agents.py`；镜像不同步时 `workflow.py check` 会失败。
