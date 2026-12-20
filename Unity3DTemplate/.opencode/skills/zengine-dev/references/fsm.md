<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 有限状态机 — FiniteStateMachine

**命名空间**：`ZEngine.AI.FSM`  
**说明**：支持主状态转换 + 并行状态节点，适合 AI Agent。

### 定义状态节点

```csharp
public class IdleState : IFsmNode
{
    public string Name => "IdleState";
    public FiniteStateMachine SubFsm => null; // 复合节点才有子 FSM

    public void OnEnter() { }
    public void OnUpdate() { }
    public void OnFixedUpdate() { }
    public void OnExit() { }
    public bool OnHandleMessage(object msg) => false;
}
```

> **注意**：`IFsmNode` 的接口方法均**不带参数**（旧版带 `FiniteStateMachine fsm` 参数，已废弃）。节点通过 `SubFsm` 属性访问子状态机。

### FiniteStateMachine 方法

| 方法 | 说明 |
|------|------|
| `Run(string entryNode)` | 启动 FSM，进入指定主状态（自动递归启动子 FSM） |
| `RunFirst()` | 启动 FSM，进入第一个节点 |
| `Transition(string nodeName)` | 切换主状态（触发当前状态 OnExit，新状态 OnEnter）；设置了 `Graph` 时会先校验转换关系 |
| `RevertToPreviousNode()` | 返回上一个节点 |
| `Update()` / `FixedUpdate()` | 驱动主状态 + 子 FSM + 所有并行状态 |
| `HandleMessage(object msg)` | 向主状态 + 子 FSM + 所有并行状态分发消息 |
| `Stop()` | 停止 FSM（先退出所有并行状态，再退出主状态） |
| `AddNode(IFsmNode node)` | 添加节点（重复添加警告） |
| `AddParallelNode(IFsmNode node)` | 添加并行状态（立即 OnEnter，不参与状态转换） |
| `RemoveParallelNode(string name)` | 移除并行状态（触发 OnExit） |
| `HasParallelNode(string name)` | 查询并行状态是否存在 |
| `CurrentNodeName` / `PreviousNodeName` | 当前 / 上一个节点名称 |
| `Graph` | `FsmGraph` 转换关系图（null 则不校验） |

### FsmGraph（转换关系图）

```csharp
var graph = new FsmGraph(globalNode: "AnyState"); // globalNode 可无条件转换到该节点
graph.AddTransition("IdleState", new List<string> { "WalkState", "TalkState" });
graph.AddTransition("WalkState", new List<string> { "IdleState" });

fsm.Graph = graph;
// Transition 时会校验："IdleState" 不能直接转到 "CombatState"（除非它是 globalNode）
```

### 示例（AI 小镇 Agent）

```csharp
var fsm = new FiniteStateMachine();
fsm.AddNode(new IdleState());
fsm.AddNode(new WalkState());
fsm.AddNode(new TalkState());

// 启动
fsm.Run("IdleState");

// 并行状态（LLM 思考、情绪系统同时运行）
fsm.AddParallelNode(new ThinkingNode());
fsm.AddParallelNode(new EmotionNode());

// 主状态切换（并行状态不受影响）
fsm.Transition("WalkState");

// 每帧驱动
fsm.Update();

// 停止（所有状态触发 OnExit）
fsm.Stop();
```

### FsmCompositeNode（复合状态，含子 FSM）

```csharp
// 复合节点通过构造函数传入名称，并设置 InitName 指定子 FSM 入口
public class CombatState : FsmCompositeNode
{
    public CombatState() : base("CombatState")
    {
        InitName = "AttackState"; // 进入该复合节点时子 FSM 启动的节点
    }
}
```

> `FsmCompositeNode` 的 `Name` 由构造参数决定（不能再 override），`InitName` 指定子 FSM 入口；进入时自动 `RunFirst()` / 按 `InitName` 启动子 FSM。

---

