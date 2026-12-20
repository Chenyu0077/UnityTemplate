<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## A* 寻路 — AStarPathFinding

**命名空间**：`MotionFramework.AI`（注意不是 `ZEngine` 命名空间）

纯托管实现的 A* 寻路（二叉最小堆 + 懒惰删除）。**非线程安全**，仅在 Unity 主线程调用。

### 核心类型

```csharp
// 节点：继承后提供世界坐标与阻挡判断
public abstract class AStarNode
{
    public abstract Vector3 Position { get; }   // 世界位置，用于启发式距离
    public abstract bool IsBlock();             // 是否阻挡
    public void ClearTemper();                  // 清理临时数据（路径结束后）
}

// 图：提供邻居、移动代价、启发式
public interface IAStarGraph
{
    IEnumerable<AStarNode> Neighbors(AStarNode node);
    float MoveCost(AStarNode from, AStarNode to);   // 实际移动代价（可含地形权重）
    float Heuristic(AStarNode from, AStarNode to);  // 启发式（必须满足可接受性）
}
```

### 寻路接口

```csharp
public static List<AStarNode> FindPath(IAStarGraph graph, AStarNode from, AStarNode to)
```

**返回值约定**：
- 返回路径节点列表，**不含 from，含 to**
- `from == to` 时返回空列表
- 无可达路径（或 from 是阻挡节点）时返回 **null**

### 辅助工具

```csharp
// 方向模板
AStarPatterns.FourDirections     // 2D 四方向
AStarPatterns.EightDirections    // 2D 八方向
AStarPatterns.DiagonalDirections // 2D 对角方向

// 启发式距离（均基于 XY 平面）
AStarHeuristic.ManhattanDist(a, b)   // 曼哈顿，适合四方向
AStarHeuristic.ChebyshevDist(a, b)   // 切比雪夫，适合八方向
AStarHeuristic.OctileDist(a, b)      // Octile，八方向更精确
AStarHeuristic.EuclideanDist(a, b)   // 欧式，任意方向
```

### 示例（网格寻路）

```csharp
public class MyGridNode : AStarNode
{
    public Vector2Int Cell;
    public bool Blocked;
    public override Vector3 Position => new Vector3(Cell.x, Cell.y, 0);
    public override bool IsBlock() => Blocked;
}

public class MyGrid : IAStarGraph
{
    public IEnumerable<AStarNode> Neighbors(AStarNode node) { /* 返回四/八方向非阻挡邻居 */ }
    public float MoveCost(AStarNode from, AStarNode to) => 1f;
    public float Heuristic(AStarNode from, AStarNode to) =>
        AStarHeuristic.OctileDist(from.Position, to.Position);
}

var path = AStarPathFinding.FindPath(grid, fromNode, toNode);
if (path != null) { /* 沿 path 移动（不含起点） */ }
```

---

