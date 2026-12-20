# ModAPI 使用文档

这里放置 ModAPI 的相关类，供 Mod 制作者调用。

## 日志（ModLogApi）

MOD 代码请统一用 `ModLogApi`（命名空间 `Hotfix.FuncModule.ModApi`）打日志，勿用 `Debug.Log`：

- 自动归属当前 MOD：OnLoad / OnUpdate / OnUnload 回调内调用**无需传 id**
- 每条同时写入该 MOD 的独立日志文件 `persistentDataPath/Mods/Logs/{你的modId}.log`，玩家可单独导出你的 MOD 日志排障
- Warning 及以上会同时进入游戏全局日志（触发快照收集），请勿用它刷屏
- 刷屏防御：每 MOD 每秒限流 60 条、单文件上限 2MB（滚动为 `.log.1`），超出的日志会被静默丢弃

```csharp
// 生命周期回调内直接调用
ModLogApi.Info("初始化完成");
ModLogApi.Warning("配置缺失，使用默认值");
ModLogApi.Error($"解析失败: {ex}");

// 自建线程/定时器等异步回调中自动归属不可用时，显式传 modId
ModLogApi.Info("my_mod", "回调收到消息");
```

注意：通过 `ModNetworkApi.OnMessage` / `OnRawMessage` 注册的消息回调内**无需**显式传 id——注册时已自动捕获归属。

## 网络能力（ModNetworkApi）

MOD 代码请统一通过 `ModNetworkApi`（命名空间 `Hotfix.FuncModule.ModApi`）访问网络能力，勿直接调用 `WebSocketMgr` / `RestApiHelper` 等内部管理器。

### 一、WebSocket 消息处理器（OnMessage）

对所有消息生效——**不管游戏内部是否处理该 type，注册了的 handler 都会被调用**（在游戏自身分发之前，并行监听、不拦截）：

```csharp
// OnLoad 中
_token = ModNetworkApi.OnMessage("my_mod.custom_event", jo =>
{
    ModLogApi.Info($"收到自定义消息: {jo["data"]}");
});

// 也可以监听游戏内置类型
_token2 = ModNetworkApi.OnMessage("sim_event", jo =>
{
    ModLogApi.Info($"旁听 sim_event: {jo["data"]?["type"]}");
});

// OnUnload 中必须注销
_token?.Dispose();
_token2?.Dispose();
```

- 消息 type 建议带 MOD 前缀（如 `my_mod.xxx`）避免与其他 MOD 冲突
- 回调在主线程执行，且在游戏处理该消息**之前**触发（handler 内不要依赖游戏已处理完的副作用状态）
- handler 无法阻止游戏对消息的正常处理；单个 handler 抛异常只记日志，不影响游戏与其他 MOD

### 二、全量消息观察（OnRawMessage）

与 OnMessage 的区别：OnRawMessage 一条订阅收到**所有**消息（适合调试日志、统计）；OnMessage 按 type 精确过滤注册（适合业务逻辑）。

```csharp
_rawToken = ModNetworkApi.OnRawMessage((type, jo) => { /* 每条消息都会触发，只读 */ });

// OnUnload 中同样 Dispose
_rawToken?.Dispose();
```

### 三、发送 WebSocket 消息（WsSendText）

把 JSON 文本原样发到当前游戏服务器（与游戏内置消息同通道）：

```csharp
// 原样 JSON 文本
ModNetworkApi.WsSendText("{\"type\":\"my_mod.ping\",\"data\":1}");

// 或用 JObject 组装
var msg = new JObject { ["type"] = "my_mod.ping", ["data"] = 1 };
ModNetworkApi.WsSendText(msg.ToString(Newtonsoft.Json.Formatting.None));
```

- 消息应包含 `type` 字段且带 MOD 前缀（如 `my_mod.xxx`），供服务端识别、其他 MOD 可用 `OnMessage` 订阅
- 未连接时进入离线队列，连接建立后自动补发（与游戏内置消息行为一致）
- 无返回值/回调：WebSocket 为单向推送，回应用 `OnMessage` 监听对应 type

### 四、调试按钮（RegisterButton）

在游戏内「MOD 调试台 → 按钮」tab 注册可点击按钮，点击即在主线程执行回调——适合"点一下跑一段测试逻辑"的场景：

```csharp
// OnLoad 中
_btnToken = ModDebugApi.RegisterButton("发送 ping 测试", () =>
{
    ModNetworkApi.WsSendText("{\"type\":\"my_mod.ping\",\"data\":1}");
    ModLogApi.Info("ping 已发送");
});

// OnUnload 中
_btnToken?.Dispose();
```

- 回调执行时日志自动归属本 MOD（无需显式传 id）
- 回调内抛异常只记日志（全局 + MOD 独立日志文件），不会中断调试台
- 未 Dispose 的注册会在 MOD 卸载时被自动清理

### 五、HTTP 通用请求

只允许相对路径（当前游戏服务器），不接受绝对 URL：

```csharp
// 响应自动反序列化（T 为你自定义的响应类型）
ModNetworkApi.HttpGet<MyResp>("/npc/list", resp => { ... }, err => { ... });
ModNetworkApi.HttpPost<MyResp>("/npc_action", new { npc_id = "张三" }, resp => { ... }, err => { ... });

// 响应以原始文本返回，可自行 JObject.Parse
ModNetworkApi.HttpGetRaw("/health", text => { ... }, err => { ... });
ModNetworkApi.HttpPostRaw("/broadcast", new { message = "hi" }, text => { ... }, err => { ... });
```

### 注意事项

1. 所有 token（`OnMessage` / `OnRawMessage` 返回的 `IDisposable`）务必在 `OnUnload` 中 Dispose；忘记注销的 handler 会在 MOD 体系整体重载时被强制清空。
2. HTTP 回调在主线程执行（UniTask 同步上下文）。
3. 编译 MOD DLL 需引用游戏的 HotUpdate.dll（热更程序集）与 Newtonsoft.Json.dll。两者游戏进程**已加载**——只需编译期引用（csproj `Private=false`），**切勿放入 MOD 的 Assembly/ 目录**：放进去会产生两份同名程序集、类型身份分裂（强转/接口判断失败，InvalidCastException）。只有游戏未附带的第三方库才放进 Assembly/。