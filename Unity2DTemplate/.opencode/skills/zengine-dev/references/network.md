<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 网络 — NetworkManager

**命名空间**：`ZEngine.Manager.Network`  
**协议支持**：TCP、UDP（LiteNetLib）、WebSocket（websocket-sharp）  
**说明**：NetworkManager 持有三个通道，所有消息基于 **Protobuf（`Google.Protobuf.IMessage`）**，连接状态变化通过 EventManager 派发事件。

### NetworkManager 属性与方法

| 成员 | 说明 |
|------|------|
| `TcpChannel` | TCP 通道实例 |
| `UdpChannel` | UDP 通道实例 |
| `WebSocketChannel` | WebSocket 通道实例 |
| `DisconnectAll()` | 断开所有通道连接 |

### 通道公共能力（NetworkChannelBase / INetworkChannel）

所有通道共有：`Name`、`ChannelType`、`State`、`IsConnected`、`Host`、`Port`，
以及 `Connect(host, port)`、`Disconnect()`、`Send(int messageId, IMessage message)`、`RegisterHandler<T>(int messageId, Action<T>)`、`UnregisterHandler(int messageId)`。

`RegisterHandler<T>` 中 `T : IMessage<T>, new()`，内部注册 `MessageParser`，性能优于反射。

### 网络事件（通过 EventManager 监听）

> **重要**：网络事件由 `EventManager.Instance.DelayMessage` 派发，即**下一帧**才送达监听者。所有事件都带 `ChannelName` 字段区分通道。

| 事件类 | 字段 |
|------|------|
| `NetworkConnectedEvent` | ChannelType / ChannelName / Host / Port |
| `NetworkDisconnectedEvent` | ChannelType / ChannelName / Reason |
| `NetworkConnectFailedEvent` | ChannelType / ChannelName / ErrorMessage |
| `NetworkErrorEvent` | ChannelType / ChannelName / ErrorMessage |
| `NetworkReconnectingEvent` | ChannelType / ChannelName / CurrentCount / MaxCount |
| `NetworkReconnectedEvent` | ChannelType / ChannelName / Host / Port |
| `NetworkReconnectFailedEvent` | ChannelType / ChannelName |

```csharp
EventManager.Instance.AddListener<NetworkConnectedEvent>(OnConnected);
EventManager.Instance.AddListener<NetworkDisconnectedEvent>(OnDisconnected);

private void OnConnected(IEventMessage msg)
{
    var e = (NetworkConnectedEvent)msg;
    Debug.Log($"[{e.ChannelName}] 已连接: {e.Host}:{e.Port}");
}

private void OnDisconnected(IEventMessage msg)
{
    var e = (NetworkDisconnectedEvent)msg;
    Debug.Log($"[{e.ChannelName}] 断开，原因: {e.Reason}");
}
```

### TcpChannel

可靠的游戏逻辑传输（登录、背包、战斗指令等），支持心跳检测与指数退避自动重连。

**消息格式**：`[Length(4字节)] + [MessageId(2字节)] + [Body(变长)]`，心跳 MessageId = `0`。

#### 属性

| 属性 | 类型 | 默认值 | 说明 |
|------|------|--------|------|
| `HeartbeatEnabled` | bool | true | 是否启用自动心跳 |
| `HeartbeatInterval` | float | 5f | 心跳发送间隔（秒） |
| `HeartbeatTimeout` | float | 15f | 单次心跳超时时间（秒） |
| `MaxHeartbeatTimeoutCount` | int | 3 | 累计超时达到该值后强制断开 |
| `AutoReconnectEnabled` | bool | true | 是否启用自动重连 |
| `ReconnectInterval` | float | 3f | 重连基础间隔（指数退避起点） |
| `MaxReconnectInterval` | float | 60f | 重连最大等待时间（指数退避上限） |
| `MaxReconnectCount` | int | 5 | 最大重连次数 |
| `IsReconnecting` | bool | — | 是否处于重连等待中 |

#### 使用示例

```csharp
var tcp = NetworkManager.Instance.TcpChannel;

tcp.HeartbeatInterval = 5f;
tcp.HeartbeatTimeout  = 15f;
tcp.MaxReconnectCount = 5;
tcp.ReconnectInterval = 3f;

tcp.Connect("127.0.0.1", 8888);
tcp.Send(1001, myLoginRequest);              // 发送 Protobuf 消息
tcp.RegisterHandler<LoginResponse>(1001, msg =>
{
    Debug.Log($"登录结果: {msg.Code}");
});
tcp.UnregisterHandler(1001);
tcp.SendHeartbeat();                          // 手动发心跳（一般无需）
tcp.Disconnect();
```

> 收到**任何**消息都会重置心跳计时；发送任意消息也会重置心跳发送计时。

### UdpChannel

实时性要求高的同步（移动、战斗、状态同步），基于 LiteNetLib。

**消息格式**：`[MessageId(2字节)] + [Body(变长)]`

#### 属性与方法

| 成员 | 说明 |
|------|------|
| `AutoReconnectEnabled` / `MaxReconnectCount` / `ReconnectInterval` | 自动重连配置（固定间隔，无指数退避） |
| `IsReconnecting` | 是否正在重连 |
| `SetConnectionKey(string key)` | 设置连接密钥（默认 `"ZEngine"`，需在 Connect 前设置） |
| `Send(int messageId, IMessage message)` | 发送（`ReliableOrdered` 可靠有序） |
| `Send(int messageId, IMessage message, DeliveryMethod deliveryMethod)` | 发送（指定 LiteNetLib 传输方式） |

```csharp
var udp = NetworkManager.Instance.UdpChannel;
udp.SetConnectionKey("my-key");
udp.Connect("127.0.0.1", 7777);

// 位置同步用不可靠传输
udp.Send(2001, new MoveMsg { X = 1, Y = 2 }, DeliveryMethod.Unreliable);
udp.Send(2002, new SkillMsg { Id = 3 });   // 默认 ReliableOrdered
```

### WebSocketChannel

实时推送、AI 对话、匹配等场景，底层 websocket-sharp，回调在后台线程触发、业务回调在主线程统一分发。

支持两种消息模式，可在同一连接上混用：

| 模式 | 帧类型 | 格式 | 适用场景 |
|------|--------|------|----------|
| **二进制（Protobuf）** | Binary | `[MessageId(2字节)] + [Body(变长)]` | 游戏逻辑、结构化数据 |
| **文本（JSON）** | Text | 任意 UTF-8 字符串 | AI 对话、灵活协议、Python/Node.js 后端 |

#### 属性

| 属性 | 类型 | 默认值 | 说明 |
|------|------|--------|------|
| `UseSsl` | bool | false | 是否使用 `wss://`（需在 `Connect(host, port)` 前设置） |
| `HeartbeatEnabled` | bool | true | 是否启用心跳 |
| `HeartbeatInterval` | float | 5f | 心跳发送间隔（秒） |
| `HeartbeatTimeout` | float | 15f | 超时未收到任何消息则断开（秒） |
| `HeartbeatMessageId` | int | 1 | 二进制心跳消息的 MessageId |
| `HeartbeatMessageFactory` | `Func<IMessage>` | null | 自定义二进制心跳消息工厂 |
| `HeartbeatTextFactory` | `Func<string>` | null | 自定义文本心跳工厂（JSON 心跳） |
| `AutoReconnectEnabled` | bool | true | 是否启用自动重连 |
| `ReconnectInterval` | float | 3f | 重连等待间隔（秒，固定） |
| `MaxReconnectCount` | int | 5 | 最大重连次数 |
| `IsReconnecting` | bool | — | 是否处于重连等待中 |

> 心跳优先级：`HeartbeatMessageFactory`（二进制）→ `HeartbeatTextFactory`（文本）→ WebSocket Ping 帧。三者均为 null 时退化为 Ping 帧。

#### 连接方式

```csharp
var ws = NetworkManager.Instance.WebSocketChannel;

// 方式一：host + port（按 UseSsl 自动拼 ws:// 或 wss:// 前缀）
ws.UseSsl = false;
ws.Connect("127.0.0.1", 9090);

// 方式二：完整 URL（推荐，支持带路径的端点）
ws.Connect("ws://127.0.0.1:9090/chat");
ws.Connect("wss://api.example.com/realtime");
```

#### 二进制消息（Protobuf）

```csharp
var ws = NetworkManager.Instance.WebSocketChannel;

// 配置（连接前设置）
ws.HeartbeatEnabled  = true;
ws.HeartbeatInterval = 10f;
ws.HeartbeatTimeout  = 30f;
// 使用 Protobuf 消息作为心跳（不设置则退化为 Ping 帧）
ws.HeartbeatMessageId      = 1;
ws.HeartbeatMessageFactory = () => new HeartbeatRequest { Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
ws.AutoReconnectEnabled = true;
ws.MaxReconnectCount    = 5;
ws.ReconnectInterval    = 3f;

ws.Connect("ws://127.0.0.1:9090/gateway");

ws.Send(2001, new ChatMessage { Text = "你好" });

ws.RegisterHandler<ChatMessage>(2001, msg => Debug.Log($"收到: {msg.Text}"));
ws.UnregisterHandler(2001);

ws.Disconnect();
```

#### 文本消息（JSON）

```csharp
var ws = NetworkManager.Instance.WebSocketChannel;

// 禁用内置心跳，由上层自行发送应用层心跳
ws.HeartbeatEnabled = false;
// 或使用文本心跳工厂
ws.HeartbeatTextFactory = () => "{\"type\":\"ping\",\"seq\":1}";

ws.AutoReconnectEnabled = true;
ws.MaxReconnectCount    = 10;

// 注册文本消息回调（主线程触发，线程安全；同一通道只支持一个文本处理器）
ws.RegisterTextHandler(text => Debug.Log($"收到 JSON: {text}"));

ws.Connect("ws://127.0.0.1:8080/leiya");
ws.SendText("{\"type\":\"chat\",\"msg\":\"hi\"}");

ws.UnregisterTextHandler();
ws.Disconnect();
```

#### 文本消息 API

| 方法 | 说明 |
|------|------|
| `SendText(string text)` | 发送 UTF-8 文本帧（异步，不阻塞主线程） |
| `RegisterTextHandler(Action<string> handler)` | 注册文本消息回调；每次调用覆盖前一个 |
| `UnregisterTextHandler()` | 注销文本消息回调 |

> **线程安全**：websocket-sharp 后台线程收到消息后入队，主线程 `Update()` 中出队并调用 handler，业务代码始终在主线程执行。连接状态事件也走同样的后台入队、主线程出队机制。

### 枚举

```csharp
enum NetworkChannelType { Tcp = 0, Udp = 1, WebSocket = 2 }

enum NetworkState { Disconnected = 0, Connecting = 1, Connected = 2, Disconnecting = 3 }

enum DisconnectReason
{
    Unknown = 0, Manual = 1, Timeout = 2,
    ServerClosed = 3, NetworkError = 4, Kicked = 5
}
```

---

