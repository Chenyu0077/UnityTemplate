//------------------------------
// MOD 日志能力门面（白名单 API）
//------------------------------

using ZEngine.Manager.Log;

namespace GameScripts.Modules.Mod
{
    /// <summary>
    /// MOD 日志门面（白名单 API）。
    /// MOD 代码请统一通过本类打日志，勿用 Debug.Log——本类会：
    /// - 自动归属当前 MOD（OnLoad/OnUpdate/OnUnload 回调内调用无需传 id）；
    /// - 每条写入该 MOD 的独立日志文件 persistentDataPath/Mods/Logs/{modId}.log，方便玩家单独导出排障；
    /// - Warning 及以上同时进入游戏全局日志（触发快照收集链路），请勿用它刷屏。
    ///
    /// 刷屏防御：每 MOD 每秒限流 60 条、单文件上限 2MB（滚动为 .log.1），超出的日志会被静默丢弃。
    /// </summary>
    public static class ModLogApi
    {
        /// <summary>最低级别日志，仅写入 MOD 独立文件</summary>
        public static void Verbose(string msg) { Write(ModLogLevel.Verbose, msg); }

        /// <summary>调试日志，仅写入 MOD 独立文件（Editor 下同时输出 Console）</summary>
        public static void Debug(string msg) { Write(ModLogLevel.Debug, msg); }

        /// <summary>常规日志，仅写入 MOD 独立文件（Editor 下同时输出 Console）</summary>
        public static void Info(string msg) { Write(ModLogLevel.Info, msg); }

        /// <summary>警告：写入独立文件，并进入游戏全局日志</summary>
        public static void Warning(string msg) { Write(ModLogLevel.Warning, msg); }

        /// <summary>错误：写入独立文件，并进入游戏全局日志（触发快照收集）</summary>
        public static void Error(string msg) { Write(ModLogLevel.Error, msg); }

        // ── 显式指定 modId 的重载 ──
        // 异步回调（如自建线程、定时器）中自动归属不可用时使用；生命周期回调与 ModNetworkApi 消息回调内无需传 id。

        /// <summary>常规日志（显式归属）</summary>
        public static void Info(string modId, string msg) { Write(ModLogLevel.Info, msg, modId); }

        /// <summary>警告（显式归属）：写入独立文件，并进入游戏全局日志</summary>
        public static void Warning(string modId, string msg) { Write(ModLogLevel.Warning, msg, modId); }

        /// <summary>错误（显式归属）：写入独立文件，并进入游戏全局日志（触发快照收集）</summary>
        public static void Error(string modId, string msg) { Write(ModLogLevel.Error, msg, modId); }

        /// <summary>
        /// 统一写入：独立文件全级别；Warning+ 额外转发全局 LogManager（进 bq.log 文件与快照链路）
        /// </summary>
        private static void Write(ModLogLevel level, string msg, string explicitModId = null)
        {
            string modId = explicitModId ?? ModLogService.CurrentModId.Value;
            if (string.IsNullOrEmpty(modId))
                modId = "unknown"; // 归属失败兜底：不抛异常不丢日志，归入 _unknown.log

            ModLogService.Write(modId, level, msg);

            if (level >= ModLogLevel.Warning)
            {
                string prefixed = $"[Mod:{modId}] {msg}";
                if (level == ModLogLevel.Warning)
                    LogManager.Instance.Warning(prefixed);
                else
                    LogManager.Instance.Error(prefixed);
            }
        }
    }
}
