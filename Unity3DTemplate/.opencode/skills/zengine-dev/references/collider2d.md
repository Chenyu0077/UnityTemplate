<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 2D 碰撞 — ColliderManager

**命名空间**：`ZEngine.Module.Collider2D`  
**依赖**：`LogManager`  
**说明**：纯代码实现的 2D 碰撞系统（非 Unity PhysX），基于空间网格（20 格）加速，支持 Line / Box / Circle / Sector / Polygon / Chain 六种碰撞体。

### 碰撞体组件（挂载到 GameObject）

| 组件 | 说明 |
|------|------|
| `LineCollider2D` | 线段碰撞体 |
| `BoxCollider2D` | 矩形碰撞体 |
| `CircleCollider2D` | 圆形碰撞体 |
| `SectorCollider2D` | 扇形碰撞体（视野检测） |
| `PolygonCollider2D` | 多边形碰撞体 |
| `ChainCollider2D` | 链式线段碰撞体 |

`OnEnable` 自动注册到 `ColliderManager`，`OnDisable` 自动注销，无需手动管理。

### BaseCollider2D 公共成员

| 成员 | 类型 | 说明 |
|------|------|------|
| `Tag` | `ColliderTag` | 碰撞体标签（None/Player/Enemy/Floor） |
| `Position` | `Vector2` | 碰撞体中心世界坐标 |
| `GizmoColor` | `Color` | Gizmos 绘制颜色（命中时自动变红，退出恢复绿色，调试用） |
| `OnTriggerEnter` / `OnTriggerStay` / `OnTriggerExit` | `Action<BaseCollider2D>` | 开始重叠 / 持续重叠（每帧）/ 结束重叠 |

**碰撞过滤矩阵**（`ColliderManager` 内置，可按需修改）：Player 与 Player/Enemy/Floor 可碰撞，Enemy 与 Player/Enemy/Floor 可碰撞，Floor 与 Player/Enemy 可碰撞。

### 静态工具 CollisionUtils

覆盖各类型之间的相交判断，命名统一为 `AIntersectsB`：

```csharp
// 线段 × 各类
bool hit = CollisionUtils.LineIntersectsBox(lineData, boxData);
// 矩形 × 圆
bool hit = CollisionUtils.BoxIntersectsCircle(boxData, circleData);
// 圆 × 圆
bool hit = CollisionUtils.CircleIntersectsCircle(c1, c2);
// 扇形 × 多边形（视野）
bool hit = CollisionUtils.SectorIntersectsPolygon(sectorData, polygonData);
// 通用两碰撞体检测
bool hit = CollisionUtils.CheckCollision(ICollider2D a, ICollider2D b);
```

**射线检测**（可选 Tag 过滤）：

```csharp
bool hit = CollisionUtils.Raycast(origin, direction, maxDistance, out RaycastHitInfo2D hitInfo);
// 指定 Tag 过滤
int count = CollisionUtils.RaycastAll(origin, direction, maxDistance, ColliderTag.Enemy, out var hits);

public struct RaycastHitInfo2D
{
    public Vector2 Point;          // 命中点
    public Vector2 Normal;         // 法线
    public float Distance;         // 距离
    public ICollider2D Collider;   // 命中的碰撞体
}
```

### 示例

```csharp
var circle = gameObject.AddComponent<CircleCollider2D>();
circle.Tag = ColliderTag.Player;
circle.OnTriggerEnter += (other) =>
{
    if (other.Tag == ColliderTag.Enemy)
        Debug.Log("接触到敌人！");
};
```

---

