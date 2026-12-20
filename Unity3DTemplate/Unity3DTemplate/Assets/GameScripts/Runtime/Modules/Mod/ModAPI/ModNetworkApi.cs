// //------------------------------
// // ZEngine
// // 作者: Chenyu
// //------------------------------

// using System;
// using GameScripts.Modules.Mod;
// using Newtonsoft.Json.Linq;

// namespace GameScripts.Modules.Mod
// {
//     /// <summary>
//     /// MOD 网络能力门面（白名单 API）。
//     /// MOD 代码请统一通过本类访问网络能力，勿直接调用 WebSocketMgr / RestApiHelper 等内部管理器——
//     /// 本门面方法即官方承诺的稳定接口，内部管理器结构可能随版本调整。
//     ///
//     /// 白名单边界：
//     /// - HTTP 仅允许相对路径（当前游戏服务器），不能访问任意外部地址；
//     /// - WS 消息处理器仅对游戏未识别的自定义消息类型生效，不能拦截/篡改游戏内置消息的处理。
//     /// </summary>
//     public static class ModNetworkApi
//     {
//         #region ── WebSocket ──

//         /// <summary>
//         /// 注册消息类型的处理器。对所有消息生效（含游戏内置类型 sim_event、world_event 等）——
//         /// 不管游戏内部是否处理该 type，注册了的 handler 都会在游戏自身分发之前被调用。
//         /// handler 是并行监听，不影响游戏对该消息的正常处理（不拦截）。
//         /// 返回 token，请在 IModEntry.OnUnload 中 Dispose 注销；忘记注销的 handler 会在 MOD 体系整体重载时被清空。
//         /// </summary>
//         /// <param name="type">消息 type 字符串，建议带 MOD 前缀避免冲突，如 "my_mod.custom_event"</param>
//         /// <param name="handler">回调（主线程执行），参数为消息原始 JObject</param>
//         /// <example>
//         /// <code>
//         /// // OnLoad 中
//         /// _token = ModNetworkApi.OnMessage("my_mod.custom_event", jo =>
//         /// {
//         ///     ModLogApi.Info($"收到自定义消息: {jo["data"]}");
//         /// });
//         /// // OnUnload 中
//         /// _token?.Dispose();
//         /// </code>
//         /// </example>
//         public static IDisposable OnMessage(string type, Action<JObject> handler)
//         {
//             // 注册时捕获归属 MOD（OnLoad 内注册时上下文有值），回调触发时临时设置——
//             // 消息回调由 WebSocketMgr 直接触发，调用栈上没有 ModContext，否则回调内 ModLogApi 无法自动归属
//             string modId = ModLogService.CurrentModId.Value;
//             if (string.IsNullOrEmpty(modId))
//                 return WebSocketMgr.Instance.RegisterModMessageHandler(type, handler);

//             return WebSocketMgr.Instance.RegisterModMessageHandler(type, jo =>
//             {
//                 var prev = ModLogService.CurrentModId.Value;
//                 ModLogService.CurrentModId.Value = modId;
//                 try { handler(jo); }
//                 finally { ModLogService.CurrentModId.Value = prev; }
//             });
//         }

//         /// <summary>
//         /// 订阅全量消息观察事件：每条 WebSocket 消息（含游戏内置类型）解析后都会触发，只读观察不拦截。
//         /// 返回 token，请在 OnUnload 中 Dispose 注销。
//         /// </summary>
//         /// <param name="observer">回调（主线程执行），参数为 (type, 原始 JObject)</param>
//         public static IDisposable OnRawMessage(Action<string, JObject> observer)
//         {
//             // 同 OnMessage：注册时捕获归属 MOD，回调触发时临时设置，保证回调内 ModLogApi 自动归属
//             string modId = ModLogService.CurrentModId.Value;
//             if (string.IsNullOrEmpty(modId))
//                 return WebSocketMgr.Instance.SubscribeRawMessage(observer);

//             return WebSocketMgr.Instance.SubscribeRawMessage((type, jo) =>
//             {
//                 var prev = ModLogService.CurrentModId.Value;
//                 ModLogService.CurrentModId.Value = modId;
//                 try { observer(type, jo); }
//                 finally { ModLogService.CurrentModId.Value = prev; }
//             });
//         }

//         /// <summary>
//         /// 发送 WebSocket 消息到当前游戏服务器（原样 JSON 文本）。
//         /// 未连接时进入离线队列，连接建立后自动补发（与游戏内置消息同通道同行为）。
//         /// </summary>
//         /// <param name="json">完整 JSON 文本，如 {"type":"my_mod.ping","data":1}</param>
//         /// <example>
//         /// <code>
//         /// ModNetworkApi.WsSendText("{\"type\":\"my_mod.ping\",\"data\":1}");
//         /// // 或
//         /// var msg = new JObject { ["type"] = "my_mod.ping", ["data"] = 1 };
//         /// ModNetworkApi.WsSendText(msg.ToString(Newtonsoft.Json.Formatting.None));
//         /// </code>
//         /// </example>
//         public static void WsSendText(string json)
//         {
//             WebSocketMgr.Instance.SendModText(json);
//         }

//         #endregion


//         #region  ── HTTP ──

//         /// <summary>
//         /// 通用 GET：请求当前游戏服务器任意接口，响应 JSON 自动反序列化为 T。
//         /// </summary>
//         /// <param name="endpoint">相对路径（以 / 开头），如 "/npc/list"；不接受绝对 URL</param>
//         public static void HttpGet<T>(string endpoint, Action<T> onSuccess, Action<string> onError = null)
//         {
//             RestApiHelper.Instance.Get(endpoint, onSuccess, onError);
//         }

//         /// <summary>
//         /// 通用 POST：请求当前游戏服务器任意接口，body 序列化为 JSON，响应反序列化为 T。
//         /// </summary>
//         /// <param name="endpoint">相对路径（以 / 开头），如 "/npc_action"；不接受绝对 URL</param>
//         /// <param name="body">请求体对象（序列化为 JSON）</param>
//         public static void HttpPost<T>(string endpoint, object body, Action<T> onSuccess, Action<string> onError = null)
//         {
//             RestApiHelper.Instance.Post(endpoint, body, onSuccess, onError);
//         }

//         /// <summary>
//         /// 通用 GET，响应以原始文本返回。MOD 未定义响应类型时使用，可自行 JObject.Parse。
//         /// </summary>
//         public static void HttpGetRaw(string endpoint, Action<string> onSuccess, Action<string> onError = null)
//         {
//             RestApiHelper.Instance.GetRaw(endpoint, onSuccess, onError);
//         }

//         /// <summary>
//         /// 通用 POST，响应以原始文本返回。MOD 未定义响应类型时使用，可自行 JObject.Parse。
//         /// </summary>
//         public static void HttpPostRaw(string endpoint, object body, Action<string> onSuccess, Action<string> onError = null)
//         {
//             RestApiHelper.Instance.PostRaw(endpoint, body, onSuccess, onError);
//         }

//         #endregion
//     }
// }
