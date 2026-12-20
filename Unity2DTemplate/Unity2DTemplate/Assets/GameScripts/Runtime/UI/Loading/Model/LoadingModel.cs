using System;
using UnityEngine;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    /// <summary>
    /// 场景过场面板的显示快照：阶段标题、补充提示和 0～1 的加载进度。
    /// 只保存展示值，真实进度由场景加载回调与节点流程上报。
    /// </summary>
    public sealed class LoadingModel : BaseModel
    {
        /// <summary>显示值变化时通知界面。</summary>
        public event Action Changed;

        /// <summary>阶段标题，说明当前正在做什么，例如“正在加载世界”。</summary>
        public string Stage { get; private set; } = "正在加载";
        /// <summary>补充提示，说明当前具体步骤；为空时隐藏。</summary>
        public string Tip { get; private set; } = "";
        /// <summary>加载进度，范围 0～1。</summary>
        public float Progress { get; private set; }

        /// <summary>
        /// 提交进度与可选文案；只有可见值变化时才通知界面，避免高频回调重复刷新。
        /// 进度会被限制在 0～1，向后回退的进度同样接受，用于合并多个加载阶段。
        /// </summary>
        public void Report(float progress, string stage = null, string tip = null)
        {
            float next = Mathf.Clamp01(progress);
            string nextStage = string.IsNullOrEmpty(stage) ? Stage : stage;
            string nextTip = tip ?? Tip;
            if (next == Progress && nextStage == Stage && nextTip == Tip) return;
            Progress = next;
            Stage = nextStage;
            Tip = nextTip;
            Changed?.Invoke();
        }

        public override void Initialize()
        {
            Stage = "正在加载";
            Tip = "";
            Progress = 0f;
            Changed = null;
        }

        public override void OnRelease() => Initialize();
    }
}
