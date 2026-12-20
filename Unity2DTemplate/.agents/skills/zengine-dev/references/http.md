<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## HTTP — HttpManager

**命名空间**：`ZEngine.Manager.Http`  
**依赖**：`LogManager`  
**底层**：`UnityWebRequest` + `UniTask`  
**默认**：Content-Type: application/json，超时 30 秒。

### 配置方法

| 方法 | 说明 |
|------|------|
| `SetBaseUrl(string url)` | 设置基础 URL，之后可使用相对路径 |
| `SetDefaultTimeout(int seconds)` | 设置默认超时时间 |
| `SetAuthorization(string token)` | 设置 Authorization 请求头 |
| `SetBearerToken(string token)` | 设置 `Bearer {token}` 格式认证头 |
| `ClearAuthorization()` | 清除认证头 |
| `SetHeader(string key, string value)` | 添加/修改默认请求头 |
| `RemoveHeader(string key)` | 移除默认请求头 |
| `ClearDefaultHeaders()` | 清空所有默认请求头 |

### 请求方法（均支持 `headers`、`timeout`、`cancellationToken` 可选参数）

| 方法 | 说明 |
|------|------|
| `GetAsync(url)` / `GetAsync<T>(url)` | GET，返回 `HttpResponse` / 自动反序列化 `HttpResponse<T>` |
| `PostAsync(url, object body = null)` / `PostAsync<T>(...)` | POST，body 自动序列化为 JSON |
| `PostJsonAsync(url, string jsonBody)` | POST 原始 JSON 字符串 |
| `PutAsync(url, body = null)` / `PutAsync<T>(...)` | PUT |
| `DeleteAsync(url)` / `DeleteAsync<T>(url)` | DELETE |
| `PostFormAsync(url, Dictionary<string,string> formData)` / `PostFormAsync<T>(...)` | 表单 POST |
| `DownloadAsync(url, IProgress<float> progress = null)` | 下载文件，返回 `HttpResponse`（字节在 `RawBytes`），支持进度回调 |
| `DownloadTextAsync(url)` | 下载文本，返回 `HttpResponse<string>` |

### HttpResponse 属性

| 属性 | 类型 | 说明 |
|------|------|------|
| `IsSuccess` | bool | 是否成功（`Result == HttpResult.Success`） |
| `StatusCode` | long | HTTP 状态码 |
| `Result` | `HttpResult` | 结果枚举 |
| `Error` | string | 错误信息 |
| `RawText` | string | 原始响应文本 |
| `RawBytes` | byte[] | 原始响应字节 |
| `Headers` | `Dictionary<string,string>` | 响应头 |
| `Data` | T（泛型版） | 反序列化后的数据 |

### HttpResult 枚举

```csharp
HttpResult.Success = 0       // 成功（2xx）
HttpResult.NetworkError = 1  // 网络连接错误
HttpResult.Timeout = 2       // 超时
HttpResult.ServerError = 3   // 服务器错误（5xx）
HttpResult.ClientError = 4   // 客户端错误（4xx）
HttpResult.ParseError = 5    // JSON 解析失败
HttpResult.Cancelled = 6     // 请求被取消（CancellationToken）
HttpResult.Unknown = 99      // 未知错误
```

### 示例

```csharp
var http = HttpManager.Instance;
http.SetBaseUrl("https://api.example.com");
http.SetBearerToken("my-jwt-token");

// GET + 反序列化
var response = await http.GetAsync<UserInfo>("/user/profile");
if (response.IsSuccess)
    Debug.Log(response.Data.Name);

// POST
var result = await http.PostAsync("/login", new { username = "admin", password = "123456" });

// 下载（带进度）
var progress = new Progress<float>(p => Debug.Log($"下载进度: {p:P0}"));
var file = await http.DownloadAsync("https://cdn.example.com/file.zip", progress: progress);
byte[] bytes = file.RawBytes;
```

---

