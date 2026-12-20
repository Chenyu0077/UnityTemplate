<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 鼠标事件 — MouseManager

**命名空间**：`ZEngine.Manager.Mouse`  
**依赖**：`LogManager`  
**说明**：基于旧版 `Input` 的高层鼠标事件（单击/双击/滚轮/拖拽），双击判定 0.25s、拖拽阈值 5 像素。

### 方法（Add 与 Remove 一一对应）

| 事件 | 回调参数 |
|------|---------|
| `AddLeftClickEvent` / `RemoveLeftClickEvent` | `Action<Vector2>`（屏幕坐标） |
| `AddLeftDoubleClickEvent` | `Action<Vector2>` |
| `AddRightClickEvent` | `Action<Vector2>` |
| `AddRightDoubleClickEvent` | `Action<Vector2>` |
| `AddScrollEvent` | `Action<MouseScrollEventArgs>` |
| `AddLeftDragBeginEvent` | `Action<Vector2>`（拖拽起点） |
| `AddLeftDraggingEvent` | `Action<MouseDragEventArgs>` |
| `AddLeftDragEndEvent` | `Action<MouseDragEventArgs>` |

### 事件数据类

```csharp
public class MouseDragEventArgs
{
    public Vector2 StartPosition;    // 拖拽起始屏幕坐标
    public Vector2 CurrentPosition;  // 当前帧屏幕坐标
    public Vector2 PreviousPosition; // 上一帧屏幕坐标
    public Vector2 Delta       => CurrentPosition - PreviousPosition; // 本帧位移
    public Vector2 TotalDelta  => CurrentPosition - StartPosition;    // 距起点总位移
}

public class MouseScrollEventArgs
{
    public float ScrollDelta; // 滚动量（正值向上，负值向下）
}
```

### 示例

```csharp
var mouse = MouseManager.Instance;

mouse.AddLeftClickEvent(pos => Debug.Log($"左键单击: {pos}"));
mouse.AddLeftDraggingEvent(args => Debug.Log($"拖拽中，delta: {args.Delta}"));
mouse.AddScrollEvent(args => CameraZoom(args.ScrollDelta));

// 不需要时移除（或组件销毁时）
mouse.RemoveLeftClickEvent(handler);
```

---

