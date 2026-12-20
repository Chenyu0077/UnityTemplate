# Luban: 运行时加载

## 推荐形态

```csharp
var tables = new GameScripts.AutoGenerate.Tables.Tables(loader);
var item = tables.TbItem.Get(1001);
```

- 一个 `Tables` 聚合所有表（模板默认 `topModule` 为 `GameScripts.AutoGenerate.Tables`）。
- 避免每张表静态全局单例（热更/测试困难）。

## Agent 检查点

1. `-c` 与 `-d` 格式匹配（如 `cs-newtonsoft-json`+`json`、`cs-bin`+`bin`）。
2. `topModule` / 命名空间与 `Assets/DataTables/luban.conf` 一致。
3. loader 指向实际数据路径；本模板通过 YooAsset 的 `ResourceManager` 读取 `Assets/GameAssets/Configs/Json/`（参考 `DemoModule`）。
4. 客户端不要加载仅 `s` group 的字段/表。

## 参考

- 运行时加载、生成目标、code-style 文档
- 示例：`luban_examples/Projects`
