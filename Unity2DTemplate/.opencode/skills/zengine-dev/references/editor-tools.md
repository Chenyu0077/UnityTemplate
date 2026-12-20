<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 编辑器工具

**命名空间**：`ZEngine.Editor`（`Assets/Plugins/ZEngine/Editor/ZEngineTools.cs`）

Unity 菜单栏 → `ZEngineTools`：

| 菜单项 | 说明 |
|--------|------|
| `ZEngineTools/生成语言包` | 运行 `Assets/DataTables/gen.bat` 生成语言包 |
| `ZEngineTools/生成FGUI包依赖表` | 扫描 `Assets/GameAssets/UI/*_fui.bytes`，生成 UI 包依赖表到 `Assets/GameAssets/Configs/UI/UIConfig.json` |

`GenerateUIConfig()` 生成的依赖表正是 FGUI `PackageUtils.GetDependencies` 读取的 `Config_UI` 配置。

---

