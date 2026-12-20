<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## UI（UGUI）— UUIManager

**命名空间**：`ZEngine.Manager.UI.UGUI`（`UBaseView` 在 `ZEngine.Manager.UI`）  
**依赖**：`ObjectPoolManager`、`ResourceManager`

ZEngine UGUI 采用 **MVC 架构**：View（显示）+ Controller（逻辑）+ Model（数据）。View/Controller/Model 关闭时统一归还 `ReferencePool`。

### UIRoot 创建方式

`UUIManager.OnInit()` 自动在场景中创建 UIRoot（ScreenSpaceOverlay Canvas，1920×1080 参考分辨率、MatchWidthOrHeight=0.5）及 7 个层级容器，并自动创建 **EventSystem**（若场景中不存在）。**无需在场景中预先放置任何 UI 对象**。

### 层级 UUILayer 枚举

```csharp
UUILayer.Background_Layer = 1000  // 背景层
UUILayer.Bottom_Layer     = 2000  // 底层（默认）
UUILayer.Middle_Layer     = 3000  // 中层
UUILayer.Top_Layer        = 4000  // 顶层
UUILayer.Window_Layer     = 5000  // 弹窗层
UUILayer.Guide_Layer      = 6000  // 引导层
UUILayer.Max_Layer        = 7000  // 最外层
```

通过 `UUIManager.Instance.GetLayer(UUILayer)` 获取对应层级的父 GameObject。

### UIViewAttribute — 元数据特性（必须标注）

所有 View 类**必须**标注 `[UIViewAttribute]`。

```csharp
[UIViewAttribute(
    location:    "UI/MainPanel",           // 资源路径（必填）
    layer:       UUILayer.Bottom_Layer,    // 所属层级（默认 Bottom_Layer）
    isSingleton: true,                     // 是否单例（默认 true）
    isFullScreen: false)]                  // 是否全屏（全屏时自动隐藏下方 View）
public class MainPanelView : UBaseView { ... }
```

`LayerType`、`IsSingleton`、`IsFullScreen` 由框架从 Attribute 初始化，**不要在子类中 override**。

### UBaseView 子节点缓存

框架在调用 `Initialize()` **之前**自动遍历 Prefab 的完整子层级，将每个节点的 `Component[]` 缓存到内部字典（key = 相对根节点的路径）。子类直接通过路径访问，无需 Inspector 拖拽赋值。

| 方法 | 说明 |
|------|------|
| `GetChild<T>(string relativePath)` | 按相对路径取子节点上第一个 T 类型组件（`T : Component`），找不到返回 null |
| `GetChildGO(string relativePath)` | 按相对路径取子节点的 GameObject，找不到返回 null |

路径格式与 `Transform.Find` 相同，如 `"Header/NameText"`。同层级存在同名子节点时，缓存只保留 Transform 顺序靠前的那个。

### View 定义规范

```csharp
using ZEngine.Manager.UI;
using ZEngine.Manager.UI.UGUI;
using UnityEngine.UI;

[UIView("UI/CharacterPanel", UUILayer.Window_Layer, isSingleton: true, isFullScreen: false)]
public class CharacterPanelView : UBaseView
{
    public override Type ControllerType => typeof(CharacterPanelController);
    public override Type ModelType      => typeof(CharacterPanelModel);

    public Text   NameText;
    public Button CloseBtn;

    public override void Initialize()
    {
        // 子节点缓存已在 Initialize 前就绪
        NameText = GetChild<Text>("Header/NameText");
        CloseBtn = GetChild<Button>("Footer/CloseBtn");
    }

    public override void OnComplete() { }

    public override void OnRelease()
    {
        _eventGroup.RemoveAllListener();
        base.OnRelease(); // 框架自动：异步路径归还对象池 / 同步路径 Destroy
    }
}
```

> `UBaseView` 常用成员：`ID`（GUID，同类型多实例时区分）、`Data`（数据模型）、`OnDataChanged`、`CanRemoved`（置 true 后下帧自动关闭）、`_eventGroup`（受保护事件组，OnRelease 自动注销）。

### Controller 定义规范

```csharp
public class CharacterPanelController : UBaseController
{
    // _view / _model 由基类 SetView() 赋值
    public override void Initialize()
    {
        var view  = _view  as CharacterPanelView;
        var model = _model as CharacterPanelModel;

        view.NameText.text = model.CharName;
        view.CloseBtn.onClick.AddListener(
            () => UUIManager.Instance.CloseView<CharacterPanelView>());
    }

    public override void OnUpdate() { /* 每帧逻辑（仅 Visible 时调用） */ }

    public override void OnRelease()
    {
        var view = _view as CharacterPanelView;
        view?.CloseBtn.onClick.RemoveAllListeners();
        base.OnRelease(); // 必须调用，清空 _view / _model
    }
}
```

### Model 定义规范

```csharp
public class CharacterPanelModel : UBaseModel
{
    public string CharName = "周巧娘";
    public int    Level    = 10;

    public override void Initialize() { }
    public override void OnRelease()
    {
        CharName = null;
        Level    = 0;
    }
}
```

### UUIManager 方法

| 方法 | 说明 |
|------|------|
| `OpenViewSync<T>(UBaseModel model = null, Action<UBaseView> onViewOpened = null)` | **同步**打开 View（直接 Instantiate，不走对象池），返回 View 实例 |
| `OpenViewAsync<T>(UBaseModel model = null, Action<UBaseView> onViewOpened = null)` | **异步**打开 View（走对象池，**回调式**，返回 void） |
| `CloseView<T>(Action onViewClosed = null)` | 按类型关闭 View（关闭最顶层的一个） |
| `CloseView(string viewID, Action onViewClosed = null)` | 按 ID 精确关闭 View |
| `CloseAll()` | 关闭并归还所有 View |
| `HasView<T>()` | 该类型 View 是否已打开 |
| `GetLayer(UUILayer layer)` | 获取对应层级的父 GameObject |

**注意**
- **`OpenViewAsync` 是 void + `onViewOpened` 回调模式**，不是 `async UniTask<T>`，不能直接 `await`；在回调里取 `view`，加载失败时回调参数为 `null`
- 单例检查在资源加载前后各做一次；已存在时直接置顶（`BringToFront`）并回调，不重复加载
- 异步路径打开成功后 `view.PoolHandle = spawn`，关闭时自动 `Restore()` 归还对象池；同步路径关闭时 `Destroy`
- 全屏 View 打开/关闭时，框架自动刷新其下所有 View 的可见性
- `CanRemoved` 每次打开都会被重置为 `false`，对象池复用时无需手动清除
- Controller/Model 通过 `ReferencePool.Spawn(view.ControllerType / ModelType)` 创建，关闭时归还引用池

### 使用示例

```csharp
// ── 同步打开 ───────────────────────────────────────────────────
var view = UUIManager.Instance.OpenViewSync<CharacterPanelView>();

// ── 异步打开（回调模式）────────────────────────────────────────
UUIManager.Instance.OpenViewAsync<CharacterPanelView>((view) =>
{
    if (view == null) { Debug.LogError("加载失败"); return; }
    (view as CharacterPanelView).Refresh();
});

// ── 异步打开（携带 Model）──────────────────────────────────────
var model = ReferencePool.Spawn<CharacterPanelModel>();
model.CharName = "李大牛";
UUIManager.Instance.OpenViewAsync<CharacterPanelView>(model, view => { });

// ── 关闭 ──────────────────────────────────────────────────────
UUIManager.Instance.CloseView<CharacterPanelView>();   // 按类型
UUIManager.Instance.CloseView(panel.ID);               // 按 ID

// ── 查询 ──────────────────────────────────────────────────────
bool isOpen = UUIManager.Instance.HasView<CharacterPanelView>();

// ── 非单例多实例（NPC 头顶标签，自管理生命周期）────────────────
[UIView("UI/World/NPCNameTag", UUILayer.Window_Layer, isSingleton: false)]
public class NPCNameTag : UBaseView
{
    void Update()
    {
        if (npc.IsDead) CanRemoved = true; // 下帧自动关闭并归还对象池
    }
}
```

### 快速入门：完整面板步骤

```
1. 定义 Model      → 继承 UBaseModel，填充数据字段
2. 定义 View       → 继承 UBaseView，标注 [UIViewAttribute]
                     Initialize() 中用 GetChild<T>("路径") 取子节点组件
3. 定义 Controller → 继承 UBaseController，Initialize() 中刷新 UI / 绑定按钮
4. 制作 Prefab     → View 组件挂到 Prefab 根节点，子节点命名与路径一致
5. 调用            → UUIManager.Instance.OpenViewSync<T>() / OpenViewAsync<T>()
```

---

