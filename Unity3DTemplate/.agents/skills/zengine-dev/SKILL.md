---
name: zengine-dev
description: "查询或调用 ZEngine 框架 API：Manager 职责、启动与生命周期、日志、事件、资源、场景、对象池、UI、FSM、输入、存档等。需要用到 ZEngine 能力或排查框架用法时使用；普通 C#/Unity 问题不需要。"
---

# ZEngine（Unity3DTemplate）

先定位要用的 Manager 或模块，再读对应参考。文档与源码不一致时以源码为准。

## 工程铁律

- 业务运行时在 `GameLogic` 程序集，Runtime 不得无条件引用 `UnityEditor`。
- 日志优先 `ZEngine.Manager.Log.LogManager`；未初始化时退回 `UnityEngine.Debug`。
- 新增模块在 `GameModules.RegisterAll` 登记，不新拆程序集。
- 异步沿用 UniTask，保留取消、异常和对象销毁语义；已有 Task 接口保持兼容。
- 池对象借还、事件订阅/解绑成对出现；不要为形式统一强制池化普通对象。
- Manager 通过 `ZEngineMain.CreateManager<T>()` 创建，不要自己 new 单例。

## 按主题读参考

| 主题 | 参考 |
|---|---|
| 架构与启动顺序 | [架构](references/architecture.md)、[快速启动](references/startup.md)、[ZEngineMain](references/core.md) |
| 基础工具 | [引用池](references/reference-pool.md)、[事件](references/event.md)、[日志](references/log.md)、[计时器](references/timer.md)、[对象池](references/object-pool.md)、[工具类](references/utilities.md) |
| 资源、场景与网络 | [资源](references/resource.md)、[场景](references/scene.md)、[网络](references/network.md)、[HTTP](references/http.md) |
| UI 与音频 | [FGUI](references/ui-fgui.md)、[UGUI](references/ui-ugui.md)、[音频](references/audio.md) |
| 游戏系统 | [FSM](references/fsm.md)、[过程状态机](references/procedure-fsm.md)、[A*](references/astar.md)、[输入](references/input.md)、[鼠标](references/mouse.md)、[2D 碰撞](references/collider2d.md)、[本地化](references/localization.md)、[存档](references/archive.md)、[时间轴](references/timeline.md) |
| 其他 | [编辑器工具](references/editor-tools.md)、[常见错误](references/troubleshooting.md)、[模块依赖](references/module-graph.md) |

## 维护

`references/` 由 `python .opencode/scripts/sync_zengine_skill.py` 从 `Docs/05-参考/ZEngine/zengine-api.md` 生成，不要手改。文档改完后重新生成；`workflow.py check` 会检测缺失、过期或残留。新增章节需同步登记到 `.opencode/scripts/workflow_lib/zengine.py` 的 `SECTIONS`。

## 验证

需要编译、测试或 Editor 查询时用 [unity-cli skill](../unity-cli/SKILL.md) 的入口：

```powershell
python .opencode/scripts/workflow.py doctor
python .opencode/scripts/workflow.py verify --profile unity
```
