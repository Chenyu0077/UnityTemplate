//------------------------------
// MOD 独立日志服务
// 每个 MOD 一个独立日志文件（persistentDataPath/Mods/Logs/{modId}.log），
// 含限流、缓冲、定期落盘与文件滚动。由 ModMgr.Update 驱动，ModLogApi / ModContext 调用。
//------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEngine;

namespace GameScripts.Modules.Mod
{

/// <summary>
/// MOD 日志级别（与 LogManager 级别对齐，MOD 侧不使用 Fatal）
/// </summary>
public enum ModLogLevel
{
    Verbose = 0,
    Debug = 1,
    Info = 2,
    Warning = 3,
    Error = 4,
}

/// <summary>
/// MOD 日志条目（内存缓冲用，UI 调试面板着色显示）
/// </summary>
internal readonly struct ModLogEntry
{
    public readonly ModLogLevel Level;
    public readonly string Line;   // 已含 "yyyy-MM-dd HH:mm:ss.fff [Level]" 前缀的完整行

    public ModLogEntry(ModLogLevel level, string line)
    {
        Level = level;
        Line = line;
    }
}

/// <summary>
/// MOD 独立日志文件服务（内部设施，MOD 作者请使用 ModAPI/ModLogApi）。
/// - 归属上下文：ModContext 在生命周期调用前设置 CurrentModId（AsyncLocal，await 续体不丢归属）
/// - 写入模型：入内存队列，ModMgr.Update 每 3 秒批量落盘；Warning/Error 立即落盘
/// - 刷屏防御：每 MOD 每秒 60 条限流，超限静默丢弃并记录抑制条数；单文件 2MB 滚动为 .log.1（只保留一代）
/// - 内存环形缓冲：每 MOD 保留最近 500 条（独立于文件 writer 生命周期），供调试面板历史回放；OnLog 事件供实时订阅
/// </summary>
public static class ModLogService
{
    /// <summary>
    /// 当前正在执行生命周期调用的 MOD id（由 ModContext 推栈设置，ModLogApi 据此自动归属）
    /// </summary>
    internal static readonly AsyncLocal<string> CurrentModId = new AsyncLocal<string>();

    /// <summary>
    /// 日志写入事件（modId 为清洗后 key）。
    /// 注意：可能在任意线程触发（MOD 自建线程打日志），订阅方需自行做主线程 marshalling；限流丢弃的条目不触发。
    /// </summary>
    internal static event Action<string, ModLogLevel, string> OnLog;

    private const int BufferCapacity = 500;   // 每 MOD 内存环形缓冲上限（条）

    private static readonly object _lock = new object();
    private static readonly Dictionary<string, ModFileLogger> _loggers = new Dictionary<string, ModFileLogger>();
    // 内存环形缓冲：独立于 _loggers 生命周期（CloseMod 不清空），禁用/卸载的 MOD 仍可查历史
    private static readonly Dictionary<string, Queue<ModLogEntry>> _buffers = new Dictionary<string, Queue<ModLogEntry>>();
    private static float _lastFlushTime;
    private static bool _quitHooked;

    /// <summary>
    /// 写入一条 MOD 日志。
    /// immediate=true 时绕过限流并立即落盘（用于 MOD 生命周期异常等关键信息，保证崩溃前排障可见）。
    /// Console 输出：Info 及以下由本服务输出（不进全局日志）；Warning 及以上由调用方转发 LogManager（其自身会输出 Console），此处不重复输出。
    /// </summary>
    internal static void Write(string modId, ModLogLevel level, string msg, bool immediate = false)
    {
        var logger = GetOrCreateLogger(modId);
        string key = logger.ModId;
        string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {msg}";
        bool accepted = logger.Enqueue(line, bypassRateLimit: immediate);
        if (immediate)
            logger.Flush();

        if (accepted)
        {
            // 入内存环形缓冲 + 触发订阅事件（限流丢弃的条目两者都不进）
            lock (_lock)
            {
                if (!_buffers.TryGetValue(key, out var q))
                    _buffers[key] = q = new Queue<ModLogEntry>(64);
                q.Enqueue(new ModLogEntry(level, line));
                while (q.Count > BufferCapacity)
                    q.Dequeue();
            }
            // 事件在所有锁之外触发，避免订阅方回调里再调本服务造成死锁
            OnLog?.Invoke(key, level, line);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Warning+ 由调用方走 LogManager（Editor/Dev 下会输出 Console），这里只补 Info 及以下，避免重复
        if (level < ModLogLevel.Warning)
            Debug.Log($"[Mod:{key}] {msg}");
#endif
    }

    /// <summary>
    /// 定期批量落盘（由 ModMgr.Update 驱动，主线程调用）
    /// </summary>
    internal static void TryFlush(float intervalSec)
    {
        if (Time.realtimeSinceStartup - _lastFlushTime < intervalSec)
            return;
        _lastFlushTime = Time.realtimeSinceStartup;
        FlushAll();
    }

    /// <summary>
    /// 刷盘所有 MOD 日志（ModMgr.OnDestroy / Application.quitting 兜底）
    /// </summary>
    internal static void FlushAll()
    {
        lock (_lock)
        {
            foreach (var logger in _loggers.Values)
                logger.Flush();
        }
    }

    /// <summary>
    /// 关闭指定 MOD 的日志 writer（MOD 卸载/重载时调用，flush 后释放文件句柄，下次写入惰性重开）
    /// </summary>
    internal static void CloseMod(string modId)
    {
        string key = SanitizeKey(modId);
        lock (_lock)
        {
            if (_loggers.TryGetValue(key, out var logger))
            {
                logger.Close();
                _loggers.Remove(key);
            }
        }
    }

    /// <summary>
    /// 重置日志子系统运行时状态：落盘并关闭所有 writer，清空 logger 表、内存缓冲与归属上下文。
    /// 用于存档重开（模块 Reset）与释放（模块 Dispose），幂等；之后写入会按原有惰性逻辑重建 writer/缓冲。
    /// 只清内存状态，不删除已落盘的日志文件——崩溃/历史日志仍是玩家排障依据。
    /// </summary>
    internal static void ResetRuntimeState()
    {
        lock (_lock)
        {
            // Close 内部先 Flush 队列再 Dispose writer，保证不丢待落盘数据
            foreach (var logger in _loggers.Values)
                logger.Close();
            _loggers.Clear();
            _buffers.Clear();
            _lastFlushTime = 0f;
        }
        // 归属上下文是 AsyncLocal（线程相关），放到锁外清理
        CurrentModId.Value = null;
    }

    private static ModFileLogger GetOrCreateLogger(string modId)
    {
        string key = SanitizeKey(modId);
        lock (_lock)
        {
            if (!_loggers.TryGetValue(key, out var logger))
            {
                // Editor 下 persistentDataPath 即工程根（Assets 同级），打包后为各平台用户数据目录
                string dir = Path.Combine(Application.persistentDataPath, "Mods", "Logs");
                logger = new ModFileLogger(key, Path.Combine(dir, key + ".log"));
                _loggers[key] = logger;

                // 兜底：BehaviourSingleton 销毁顺序不可控，挂一次进程退出回调保证落盘
                if (!_quitHooked)
                {
                    Application.quitting += FlushAll;
                    _quitHooked = true;
                }
            }
            return logger;
        }
    }

    /// <summary>
    /// 拷贝返回指定 MOD 的缓冲日志（UI 调试面板历史回放用；锁内拷贝，线程安全）
    /// </summary>
    internal static List<ModLogEntry> GetRecentLines(string modId)
    {
        string key = SanitizeKey(modId);
        lock (_lock)
        {
            if (!_buffers.TryGetValue(key, out var q))
                return new List<ModLogEntry>();
            return new List<ModLogEntry>(q);
        }
    }

    /// <summary>
    /// 清空指定 MOD 的内存缓冲（调试面板"清空"按钮）
    /// </summary>
    internal static void ClearBuffer(string modId)
    {
        lock (_lock)
        {
            _buffers.Remove(SanitizeKey(modId));
        }
    }

    /// <summary>
    /// modId 清洗：只保留安全字符，防止路径穿越/非法文件名（OnLog 事件携带的 key 也用此清洗结果）
    /// </summary>
    internal static string SanitizeKey(string modId)
    {
        if (string.IsNullOrEmpty(modId))
            return "_unknown";
        string cleaned = Regex.Replace(modId, @"[^A-Za-z0-9_\-.]", "_");
        return string.IsNullOrEmpty(cleaned) ? "_unknown" : cleaned;
    }
}

/// <summary>
/// 单个 MOD 的日志文件 writer：内存队列缓冲、每秒限流、2MB 滚动（.log.1，只保留一代）
/// </summary>
internal class ModFileLogger
{
    private const long MaxFileBytes = 2 * 1024 * 1024; // 单文件上限 2MB
    private const int RateLimitPerSecond = 60;         // 每 MOD 每秒最多写入条数
    private const int FlushThreshold = 128;            // 队列超过该条数立即落盘（不必等定期 Flush）

    private readonly object _lock = new object();
    private readonly Queue<string> _pending = new Queue<string>();
    private readonly string _path;
    private readonly string _rollPath;

    private StreamWriter _writer;
    private long _bytesWritten;
    private int _windowCount;     // 当前 1 秒窗口内已接受的条数
    private int _windowStartTick; // 窗口起始 Environment.TickCount（ms）
    private int _suppressed;      // 当前窗口被限流丢弃的条数

    /// <summary>清洗后的 modId（Console 前缀展示用）</summary>
    public string ModId { get; }

    public ModFileLogger(string modId, string path)
    {
        ModId = modId;
        _path = path;
        _rollPath = path + ".1";
        _windowStartTick = Environment.TickCount;
    }

    /// <summary>
    /// 日志入队。bypassRateLimit=true 时绕过限流（关键日志），否则超过每秒上限后静默丢弃并计数。
    /// 返回 true=已入队；false=被限流丢弃（此类条目不进内存缓冲、不触发 OnLog）
    /// </summary>
    public bool Enqueue(string line, bool bypassRateLimit)
    {
        lock (_lock)
        {
            int now = Environment.TickCount;
            if (now - _windowStartTick >= 1000)
            {
                // 窗口滚动：上一窗口有被抑制的日志时补记一条，便于发现 MOD 刷屏
                if (_suppressed > 0)
                    _pending.Enqueue($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [Warning] [rate-limited] suppressed {_suppressed} logs in last second");
                _windowStartTick = now;
                _windowCount = 0;
                _suppressed = 0;
            }

            if (!bypassRateLimit && _windowCount >= RateLimitPerSecond)
            {
                _suppressed++;
                return false;
            }
            _windowCount++;
            _pending.Enqueue(line);

            if (_pending.Count >= FlushThreshold)
                FlushLocked();
            return true;
        }
    }

    /// <summary>
    /// 批量落盘（主线程调用；队列空时仅 flush writer）
    /// </summary>
    public void Flush()
    {
        lock (_lock)
        {
            FlushLocked();
        }
    }

    /// <summary>
    /// 落盘并释放 writer（MOD 卸载/重载），下次写入惰性重开
    /// </summary>
    public void Close()
    {
        lock (_lock)
        {
            FlushLocked();
            _writer?.Dispose();
            _writer = null;
        }
    }

    private void FlushLocked()
    {
        if (_pending.Count == 0)
        {
            TryFlushWriter();
            return;
        }

        try
        {
            EnsureWriter();
            while (_pending.Count > 0)
            {
                string line = _pending.Dequeue();
                _writer.WriteLine(line);
                _bytesWritten += line.Length + 2; // 近似字节数（UTF-8 中文偏大，作为滚动阈值足够）
            }
            TryFlushWriter();

            if (_bytesWritten >= MaxFileBytes)
                Roll();
        }
        catch (Exception)
        {
            // 落盘失败（文件被玩家/其他程序占用、磁盘满等）：吞掉异常，避免沿 ModMgr.Update/退出回调炸出去。
            // 当前写入失败的条目丢失，队列中剩余条目保留，下次 Flush 重开 writer 再试。
            try { _writer?.Dispose(); } catch (Exception) { }
            _writer = null;
        }
    }

    /// <summary>
    /// flush writer 内部缓冲，失败静默（句柄关闭时已写内容仍会尽量落盘）
    /// </summary>
    private void TryFlushWriter()
    {
        try { _writer?.Flush(); }
        catch (Exception) { }
    }

    private void EnsureWriter()
    {
        if (_writer != null)
            return;

        string dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        bool exists = File.Exists(_path);
        _writer = new StreamWriter(_path, append: true, new UTF8Encoding(false)) { AutoFlush = false };
        // 追加场景沿用已有文件大小继续累计，尽快触发滚动
        _bytesWritten = exists ? new FileInfo(_path).Length : 0;
    }

    /// <summary>
    /// 滚动：当前文件改名 .log.1（覆盖旧滚动文件），再新开
    /// </summary>
    private void Roll()
    {
        _writer.Dispose();
        _writer = null;
        try
        {
            if (File.Exists(_rollPath))
                File.Delete(_rollPath);
            File.Move(_path, _rollPath);
        }
        catch (Exception)
        {
            // 滚动失败（文件被占用抛 IOException/UnauthorizedAccessException 等）不影响后续写入，
            // 按原文件继续追加，下次 Flush 再尝试滚动
        }
        _bytesWritten = 0;
        EnsureWriter();
    }
}
}
