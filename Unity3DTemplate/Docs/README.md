# Unity3DTemplate 文档索引

> 状态：维护中
> 更新：2026-12-12
> 文档根目录：`Docs/`；规则与命令入口见仓库根 `AGENTS.md`。

本仓库是 **3D 模板工程**：保留 ZEngine / YooAsset / UniTask / FairyGUI / Luban 工具链与 OpenCode 工作流，
业务玩法只保留一个可运行的示例场景（`Demo`）。2D 版本见独立仓库 `Unity2DTemplate`。

## 阅读路径

| 场景 | 顺序 |
|---|---|
| 刚拿到模板 | [项目说明](01-项目/项目说明.md) → [模块与进度](01-项目/模块与进度.md) |
| 加一个模块 / 改流程 | [模块生命周期契约](03-架构/模块生命周期契约.md) → [项目说明](01-项目/项目说明.md) |
| 了解 AI 工作流 | [AI 工作流指南](04-指南/AI工作流指南.md) → [测试与验收指南](04-指南/测试与验收指南.md) |
| 做界面 | [FairyGUI 制作规范](04-指南/FairyGUI/制作规范.md) → [全自动发布与刷新](04-指南/FairyGUI/自动发布与刷新.md) |
| 改配表 | `Assets/DataTables/` + `luban-dev` skill |
| 查框架 API | [ZEngine API](05-参考/ZEngine/zengine-api.md) |

## 目录

```text
Docs/
├── 01-项目/           项目定位、启动链路、模块现状
├── 03-架构/           模块生命周期契约
├── 04-指南/           AI 工作流指南、测试与验收指南、FairyGUI 面板制作与发布入口
└── 05-参考/ZEngine/    ZEngine Manager / UI / 存档等 API 参考
```

## 文档规范

1. 新文档归入对应目录并登记到本索引；一个主题一个事实源。
2. 标题后写状态块：`> 状态：维护中 / 参考手册 / 生成物 / 历史记录` 与 `> 更新：YYYY-MM-DD`。
3. 链接使用相对路径；提交前运行 `python .opencode/scripts/workflow.py verify --profile docs`。
