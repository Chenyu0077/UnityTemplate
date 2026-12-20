---
name: luban-dev
description: "Unity2DTemplate 的 Luban 配表入口：新增数据表、设计 schema、填写 Excel、排查导表错误、编写校验、接入运行时加载。用于修改 Assets/DataTables 或处理 Luban 生成代码时。"
---

# Luban（Unity2DTemplate）

工程全部住在 `Unity2DTemplate/Assets/DataTables`；先核对实际文件，再按任务读对应参考。

## 当前位置

| 项 | 值 |
|---|---|
| 生成器 | `Unity2DTemplate/Tools/Luban/Luban.dll`（5.1.0） |
| 查询 / 校验 | `Unity2DTemplate/Tools/Luban.Agent/Luban.Agent.dll` |
| MCP | `luban` 服务器，`.opencode/opencode.jsonc` |
| 配置 / 数据 | `luban.conf`、`Data/`（`__tables__` / `__beans__` / `__enums__`） |
| 生成命令 | `gen.bat` / `gen.sh` |
| 代码输出 | `Assets/GameScripts/Runtime/AutoGenerate/Tables`（顶层命名空间 `GameScripts.AutoGenerate.Tables`） |
| 数据输出 | `Assets/GameAssets/Configs/Json` |

## 硬性规则

- **Schema 是契约**：不要为了让生成通过而擅自改类型、主键或分组；先修数据或确认后再改 schema。
- Excel sheet 的 A1 必须以 `##` 开头，否则整张表被忽略。
- 新表必须写入 `Data/__tables__.xlsx`，否则不会被收集。
- `c` 客户端、`s` 服务器、`e` 编辑器；不要把 `s` 字段泄漏到 `c`。
- 发布与 CI 用 `--strict`；排错用 `--errorFormat json`；查询/校验优先 `Luban.Agent`。
- 不手改 `output/` 与 AutoGenerate 下的生成文件。

## 按任务读参考

| 任务 | 参考 |
|---|---|
| 新增表并导出 | [加表](references/add-table.md) |
| 设计 bean / 枚举 / 多态 / 容器 | [schema 设计](references/schema-design.md) |
| 填 Excel、解释表头 | [Excel 填表](references/excel-fill.md) |
| 导表失败、校验报错 | [生成排错](references/generate-debug.md) |
| 写 ref / range / path 等校验 | [校验器](references/validator.md) |
| 接入生成代码、Tables 加载 | [运行时加载](references/runtime-load.md) |

## 常用命令

从 `Unity2DTemplate/Assets/DataTables` 执行：

```powershell
# 校验（不产出文件）
dotnet ../../Tools/Luban.Agent/Luban.Agent.dll validate --conf luban.conf -t all

# 列表 / 查结构
dotnet ../../Tools/Luban.Agent/Luban.Agent.dll list-tables --conf luban.conf -t all
dotnet ../../Tools/Luban.Agent/Luban.Agent.dll describe --conf luban.conf -t all --name Tbitem

# 生成
./gen.bat
```

MCP 可用时优先用 `list_tables` / `get_schema` / `validate` / `generate`，少拼命令行。
