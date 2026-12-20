<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 过程状态机 — ProcedureFsm

**命名空间**：`ZEngine.AI.FSM`  
**说明**：线性流程控制，适合游戏启动流程、关卡过场。

### 方法

| 方法 | 说明 |
|------|------|
| `AddNode(IFsmNode node)` | 添加流程节点（按添加顺序排列） |
| `Run()` | 启动，**从第一个节点开始**（无参数） |
| `Update()` / `FixedUpdate()` | 驱动当前节点 |
| `Switch(string nodeName)` | 切换到指定节点 |
| `SwitchNext()` | 切换到下一个节点（已是末尾则警告） |
| `SwitchLast()` | 切换到上一个节点（已是开头则警告） |
| `Stop()` | 停止 |
| `Current` / `Previous` | 当前 / 上一个节点名称（string） |

### 示例（启动流程）

```csharp
var procedure = new ProcedureFsm();
procedure.AddNode(new InitProcedure());
procedure.AddNode(new UpdateProcedure());
procedure.AddNode(new LoginProcedure());
procedure.AddNode(new MainMenuProcedure());

procedure.Run(); // 从 InitProcedure 开始

// 流程内部调用
procedure.SwitchNext(); // InitProcedure → UpdateProcedure
```

---

