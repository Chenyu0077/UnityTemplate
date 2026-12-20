<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## UI（FGUI）— UIManager

**命名空间**：`ZEngine.Manager.UI`  
**依赖**：`LogManager`、`ResourceManager`  
**说明**：基于 FairyGUI 的 UI 管理，架构同 UGUI（MVC），基类为 `BaseView`、`BaseController`、`BaseModel`。View/Controller/Model 均通过 `ReferencePool` 管理。初始化时设置 1920×1080 等比缩放，`StageCamera` depth = 100（保证显示在 UGUI 之上）。

### EUILayer 枚举（7 层）

```csharp
EUILayer.Background_Layer = 1000  // 背景层
EUILayer.Bottom_Layer     = 2000  // 底层（默认）
EUILayer.Middle_Layer     = 3000  // 中层
EUILayer.Top_Layer        = 4000  // 上层
EUILayer.Window_Layer     = 5000  // 弹窗层
EUILayer.Guide_Layer      = 6000  // 引导层
EUILayer.Max_Layer        = 7000  // 最外层
```

### UIManager 方法

| 方法 | 说明 |
|------|------|
| `OpenViewSync<T>(BaseModel model = null, Action<BaseView> onViewOpend = null)` | **同步**打开 View（`T : BaseView, new()`），返回 View 实例 |
| `OpenViewAsync<T>(BaseModel model = null, Action<BaseView> onViewOpend = null)` | **异步**打开 View，返回 `async UniTask<T>`，可直接 `await` |
| `CloseView<T>(string viewID = "", Action onViewClosed = null)` | 按类型（或指定 ID）关闭 View，未传 ID 时关闭该类型最后打开的一个 |
| `CloseView(string viewID = "", Action onViewClosed = null)` | 按 ID 精确关闭 |
| `CloseAll()` | 关闭所有 View（同时归还 Controller/Data/View 引用） |
| `GetView<T>()` | 获取已打开的 View 实例，未打开返回 null |
| `CloseViewByLayer(EUILayer layer, Action onViewClosed = null)` | 关闭指定层级的所有 View |
| `GetLayer(EUILayer layer)` | 获取对应层级的父容器（`GComponent`） |
| `GetLayerOrder(BaseView view)` | 获取 View 在当前层级的 index |

**注意**
- `OpenViewSync` / `OpenViewAsync` 打开前都会**先关闭弹窗层（Window_Layer）所有 UI**
- 同步打开时若单例已存在：归还新建 View，重新赋值 Model，置顶后返回已存在实例
- 异步打开时若单例已存在：仅置顶并返回已存在实例（不重新赋值 Model）
- View 基类 `BaseView` 的 `LayerType` / `IsSingleton` / `ModelType` / `ControllerType` 是 `virtual` 属性，可覆盖（如 `public override EUILayer LayerType => EUILayer.Window_Layer;`）
- `BaseView` 不是 MonoBehaviour，资源（自身 `_fui.bytes` 及依赖包）通过 YooAsset 加载，`OnRelease` 中自动释放句柄、卸载组件

### View 定义规范

```csharp
public class MainView : BaseView
{
    public override EUILayer LayerType => EUILayer.Bottom_Layer;

    public override void Initialize()
    {
        // 初始化包名/组件名等（例：_pkgName = "Main"; _resName = "MainView";）
    }

    public override void OnComplete()
    {
        // View 加载完成后调用（_view 已可用）
    }

    public override void OnRelease()
    {
        base.OnRelease(); // 释放资源、注销事件
    }
}
```

### Controller / Model 定义规范

```csharp
public class MainController : BaseController
{
    public override void Initialize()
    {
        var view  = _view  as MainView;
        var model = _model as MainModel;
        // 绑定组件 / 事件
    }
    public override void OnUpdate() { }
    public override void OnRelease() { base.OnRelease(); }
}

public class MainModel : BaseModel
{
    public string Title;
    public override void Initialize() { Title = "默认标题"; }
    public override void OnRelease() { Title = null; }
}
```

### 使用示例

```csharp
// 异步打开（await）
var view = await UIManager.Instance.OpenViewAsync<MainView>();

// 同步打开（带 Model）
var model = ReferencePool.Spawn<MainModel>();
model.Title = "我的小镇";
UIManager.Instance.OpenViewSync<MainView>(model);

// 关闭
UIManager.Instance.CloseView<MainView>();
UIManager.Instance.CloseView(view.ID);
UIManager.Instance.CloseViewByLayer(EUILayer.Window_Layer);
```

### BaseView 布局辅助

| 方法 | 说明 |
|------|------|
| `SetToCorner(ScreenCorner corner, float marginX, float marginY)` | 对齐到屏幕四角（TopLeft/TopRight/BottomLeft/BottomRight） |
| `SetToCenter()` | 屏幕中心 |
| `SetToEdgeCenter(ScreenEdge edge, float offset = 0f)` | 对齐到屏幕四边中间（TopCenter/BottomCenter/LeftCenter/RightCenter） |
| `GetPosition(ScreenCorner corner, float marginX, float marginY)` | 计算角落位置 |

---

