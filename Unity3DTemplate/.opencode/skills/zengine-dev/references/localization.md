<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 本地化 — LocalizationManager

**命名空间**：`ZEngine.Manager.Localization`  
**依赖**：`LogManager`、`ResourceManager`、`EventManager`

### Language 枚举

```csharp
public enum Language { zh, en }  // 目前仅简体中文与英文
```

### 配置数据源

本地化文本/字体**不是框架内置表**，需要先注册取数委托：

```csharp
LocalizationManager.Instance.SetLocalizationData(
    textFunc: (fieldName, language) => MyConfig.GetText(fieldName, language), // (字段名, 语言) → 文本
    fontFunc: language => $"Fonts/{language}"                                  // 语言 → 字体资源路径
);
```

### 方法

| 方法 | 说明 |
|------|------|
| `ChangeLanguage(Language language)` | 切换语言，广播 `LocalizationMsg` 事件，已绑定的文本组件自动刷新 |
| `GetCurrentLanguage()` | 当前语言（字符串） |
| `GetAllLanguages()` | 全部语言种类（`string[]`） |
| `GetText(string fieldName)` | 获取本地化文本；未注册委托/取不到时返回 `[Missing Text: xxx]` 并告警 |
| `GetFontPath()` | 获取当前语言字体资源路径 |
| `GetAssetPath(string assetName)` | 获取本地化资源路径（图片等） |

### LocalizationTextBind 组件

挂载在 Text / TextMeshProUGUI 组件同一 GameObject 上，Inspector 设置 `fieldName` 后自动监听 `LocalizationMsg` 事件，语言切换时自动刷新文本与字体。同时支持 `UnityEngine.UI.Text` 和 `TextMeshProUGUI`。

```csharp
// 例：切换语言
LocalizationManager.Instance.ChangeLanguage(Language.en);

// 代码获取文本
string text = LocalizationManager.Instance.GetText("ui.start_button");
```

---

