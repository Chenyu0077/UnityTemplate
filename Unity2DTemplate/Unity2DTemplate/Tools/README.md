# Tools

随工程提交的本地工具链（开箱即用；升级或重建参考下方命令）。

## Luban（5.1.0）

| 目录 | 用途 |
|---|---|
| `Luban/` | 主生成器 `Luban.dll`，`gen.bat` 调用 |
| `Luban.Agent/` | 只读查询/校验 CLI（`validate` / `schema` / `list-tables` / `describe`） |
| `Luban.Mcp/` | MCP Server，`.opencode/opencode.jsonc` 注册为 `luban` |

- `Luban` 来自官方 5.1.0 发布包。
- `Luban.Agent` / `Luban.Mcp` 由 [luban 源码](https://github.com/focus-creative-games/luban) `main`（`87f3b2f`）编译：

```powershell
dotnet publish src/Luban.Agent/Luban.Agent.csproj -c Release -o <repo>/Unity2DTemplate/Tools/Luban.Agent
dotnet publish src/Luban.Mcp/Luban.Mcp.csproj -c Release -o <repo>/Unity2DTemplate/Tools/Luban.Mcp
```

升级时三者一起替换，并保持 `.opencode/skills/luban-dev/` 与 `Assets/DataTables/luban.conf` 的路径说明一致。
