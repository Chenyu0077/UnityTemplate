//------------------------------
// ZEngine
// 作者: Chenyu
//------------------------------

using System;
using System.Collections.Generic;
using ZEngine.Manager.Log;

namespace GameScripts.Modules.Mod
{
    /// <summary>
    /// MOD 调试按钮注册（配合游戏内 ModDebugView「按钮」tab）。
    /// MOD 在 OnLoad 中注册按钮，注册后出现在调试台按钮页，点击即在主线程执行回调——
    /// 适合后端接口测试等"点一下跑一段逻辑"的场景。
    ///
    /// 生命周期：
    /// - 返回 token，OnUnload 中 Dispose 注销（推荐）；
    /// - MOD 卸载时未注销的按钮会被 ModContext 自动清理，不会残留陈旧回调。
    /// </summary>
    public static class ModDebugApi
    {
        /// <summary>已注册的调试按钮（modId + 名称 + 回调），供调试台渲染</summary>
        internal readonly struct DebugButton
        {
            public readonly string ModId;
            public readonly string Name;
            public readonly Action Callback;

            public DebugButton(string modId, string name, Action callback)
            {
                ModId = modId;
                Name = name;
                Callback = callback;
            }
        }

        // MOD 生命周期（OnLoad/OnUnload）都在主线程，无需加锁
        internal static readonly List<DebugButton> Buttons = new List<DebugButton>();

        /// <summary>按钮列表变化（注册/注销/清理）时触发，调试台据此刷新（主线程）</summary>
        internal static event Action OnButtonsChanged;

        /// <summary>
        /// 注册调试按钮。请在 OnLoad 中调用（此时能自动捕获归属 MOD）。
        /// </summary>
        /// <param name="name">按钮显示名，如 "发送 ping 测试"</param>
        /// <param name="callback">点击执行的回调（调试台主线程触发，执行时日志自动归属本 MOD）</param>
        /// <example>
        /// <code>
        /// // OnLoad 中
        /// _btnToken = ModDebugApi.RegisterButton("发送 ping", () =>
        /// {
        ///     ModNetworkApi.WsSendText("{\"type\":\"my_mod.ping\"}");
        /// });
        /// // OnUnload 中
        /// _btnToken?.Dispose();
        /// </code>
        /// </example>
        public static IDisposable RegisterButton(string name, Action callback)
        {
            if (string.IsNullOrEmpty(name) || callback == null)
            {
                LogManager.Instance.Warning("[ModDebugApi] RegisterButton: name 或 callback 为空，忽略");
                return null;
            }

            // 注册时捕获归属 MOD（OnLoad 内上下文有值），回调执行时还原——
            // 保证回调内 ModLogApi 日志自动归属（与 ModNetworkApi.OnMessage 同机制）
            string modId = ModLogService.CurrentModId.Value;
            if (string.IsNullOrEmpty(modId))
                modId = "unknown";

            var button = new DebugButton(modId, name, callback);
            Buttons.Add(button);
            OnButtonsChanged?.Invoke();
            return new ButtonToken(() =>
            {
                Buttons.Remove(button);
                OnButtonsChanged?.Invoke();
            });
        }

        /// <summary>清理指定 MOD 注册的全部调试按钮（ModContext 卸载时调用，兜底未 Dispose 的注册）</summary>
        internal static void ClearModButtons(string modId)
        {
            if (string.IsNullOrEmpty(modId)) return;
            if (Buttons.RemoveAll(b => b.ModId == modId) > 0)
                OnButtonsChanged?.Invoke();
        }

        /// <summary>清空全部已注册的调试按钮（模块 Reset/Dispose 时调用，避免跨局残留陈旧回调）</summary>
        internal static void ClearAllButtons()
        {
            if (Buttons.Count == 0) return;
            Buttons.Clear();
            OnButtonsChanged?.Invoke();
        }

        /// <summary>注册/注销 token</summary>
        private class ButtonToken : IDisposable
        {
            private Action _dispose;
            public ButtonToken(Action dispose) { _dispose = dispose; }
            public void Dispose()
            {
                _dispose?.Invoke();
                _dispose = null;
            }
        }
    }
}
