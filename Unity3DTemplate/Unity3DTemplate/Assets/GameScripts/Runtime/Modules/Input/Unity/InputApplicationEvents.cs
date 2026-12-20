using UnityEngine;

namespace GameScripts.Modules.Input
{
    /// <summary>把 Unity 的窗口焦点变化和暂停/恢复事件转发给输入服务，以便统一中断按住类输入并取消改键。</summary>
    public sealed class InputApplicationEvents : MonoBehaviour
    {
        internal GameInput Service;
        private void OnApplicationFocus(bool focus) => Service?.SetFocus(focus);
        private void OnApplicationPause(bool paused) => Service?.SetPaused(paused);
    }
}
