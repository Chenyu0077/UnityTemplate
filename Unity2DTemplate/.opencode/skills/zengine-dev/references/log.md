<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 日志系统 — LogManager

**命名空间**：`ZEngine.Manager.Log`  
**说明**：基于 BqLog 的持久化日志系统。`LogManager` 创建后自动通过 `ZEngineLog.SetCallback` 接管框架日志输出。

### 日志输出（六等级）

| 方法 | 等级 | 说明 |
|------|------|------|
| `LogManager.Instance.Verbose(string msg)` | VERBOSE | 最详细，仅调试用 |
| `LogManager.Instance.Debug(string msg)` | DEBUG | 调试信息 |
| `LogManager.Instance.Info(string msg)` | INFO | 一般信息 |
| `LogManager.Instance.Warning(string msg)` | WARNING | 警告 |
| `LogManager.Instance.Error(string msg)` | ERROR | 错误（同时触发紧急日志上传） |
| `LogManager.Instance.Fatal(string msg)` | FATAL | 致命错误（同时触发紧急日志上传） |

### 常用功能

| 方法 | 说明 |
|------|------|
| `TakeSnapShot(string snapshotName = "localtime")` | 抓取最近一段时间的日志快照（字符串），`snapshotName` 指定时间显示格式（如 `"localtime"`、`"UTC+8"`） |
| `Flush()` | 强制刷新日志缓冲区到磁盘 |
| `GetLog()` | 获取底层 `bq.log` 对象，使用 BqLog 特有功能 |
| `DecodeLogFileToString(path, privKey = "")` | 解码 BqLog 二进制日志文件为字符串（压缩日志需传私钥） |
| `DecodeLogFileToFile(srcPath, outPath, privKey = "")` | 解码日志文件并直接写入输出文件，返回是否成功 |

**日志上传**：`Error` / `Fatal` 时框架自动 `Flush` 并通过 `HttpManager.PostAsync` 把日志快照上传到 `_upLoadUrl`（`LogManager.cs` 中的常量，需自行配置服务器地址），Payload 结构见 `LogUploadPayLoad`。

**日志配置**：全局类 `LogConfig` 提供三个 Appender（Console / TextFile / CompressedFile）的开关与参数，默认开启文件与压缩日志输出。修改字段后重启生效。

**框架内部日志**：`ZEngineLog.Log / Warning / Error / Exception(string)`，自动路由到 LogManager；也可通过 `ZEngineLog.RegisterCallback` 追加自定义回调。

**依赖**：`Error`/`Fatal` 上传需要已创建 `HttpManager`。

---

