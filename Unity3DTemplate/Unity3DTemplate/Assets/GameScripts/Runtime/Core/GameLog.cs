using System;
using UnityEngine;
using ZEngine.Core;
using ZEngine.Manager.Log;

namespace GameScripts.Core
{
    /// <summary>
    /// 业务日志入口：优先写入 <see cref="LogManager"/>（进 bq.log），
    /// 引擎日志尚未初始化时回退到 Unity 控制台。
    /// </summary>
    public static class GameLog
    {
        public static void Info(string message) => Write(EMessage.Info, message);
        public static void Warning(string message) => Write(EMessage.Warning, message);
        public static void Error(string message) => Write(EMessage.Error, message);

        private enum EMessage { Info, Warning, Error }

        private static void Write(EMessage level, string message)
        {
            // ManagerSingleton.Instance 在未初始化时会抛异常，必须先问 ZEngineMain。
            if (ZEngineMain.Contains(typeof(LogManager)))
            {
                switch (level)
                {
                    case EMessage.Info: LogManager.Instance.Info(message); break;
                    case EMessage.Warning: LogManager.Instance.Warning(message); break;
                    default: LogManager.Instance.Error(message); break;
                }
                return;
            }

            switch (level)
            {
                case EMessage.Info: Debug.Log(message); break;
                case EMessage.Warning: Debug.LogWarning(message); break;
                default: Debug.LogError(message); break;
            }
        }

        /// <summary>记录异常；<paramref name="context"/> 用于补充发生位置。</summary>
        public static void Exception(Exception error, string context = null)
        {
            string message = string.IsNullOrEmpty(context) ? error?.ToString() : context + "：" + error;
            Error(message);
        }
    }
}
