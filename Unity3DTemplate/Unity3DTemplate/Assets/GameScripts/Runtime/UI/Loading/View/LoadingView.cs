using System;
using FairyGUI;
using UnityEngine;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    /// <summary>
    /// 场景切换期间的全屏过场界面：遮罩、阶段标题、进度条、百分比和补充提示。
    /// 源组件位于 Loading 包的 Com/LoadingLayout 与 View/LoadingView。
    /// </summary>
    public sealed class LoadingView : BaseView
    {
        /// <summary>过场需要覆盖包括弹窗在内的所有界面，因此使用最高层。</summary>
        public override EUILayer LayerType => EUILayer.Max_Layer;
        public override bool IsSingleton => true;

        public GComponent Layout { get; private set; }
        public GGraph ProgressTrack { get; private set; }
        public GGraph ProgressFill { get; private set; }
        public GTextField TitleTxt { get; private set; }
        public GTextField PercentTxt { get; private set; }
        public GTextField TipTxt { get; private set; }

        public override void Initialize()
        {
            base.Initialize();
            _pkgName = "Loading";
            _resName = "LoadingView";
            ModelType = typeof(LoadingModel);
            ControllerType = typeof(LoadingController);
            CanRemoved = false;
        }

        public override void OnComplete()
        {
            base.OnComplete();
            Layout = _view.GetChild("layout").asCom;
            ProgressTrack = Layout.GetChild("progressTrack").asGraph;
            ProgressFill = Layout.GetChild("progressFill").asGraph;
            TitleTxt = Layout.GetChild("titleTxt").asTextField;
            PercentTxt = Layout.GetChild("percentTxt").asTextField;
            TipTxt = Layout.GetChild("tipTxt").asTextField;

            // 逐像素覆盖屏幕：背景铺满，内容按设计尺寸居中，超宽或超高时裁掉两侧留白。
            _view.SetSize(GRoot.inst.width, GRoot.inst.height);
            _view.AddRelation(GRoot.inst, RelationType.Size);
            _view.onSizeChanged.Add(ResizeLayout);
            ResizeLayout();
        }

        /// <summary>按模型刷新标题、提示、百分比和进度条填充宽度。</summary>
        public void Refresh(LoadingModel model)
        {
            // 过场包缺失时 View 可能只完成了部分绑定，缺失节点直接跳过，避免阻断场景切换。
            if (TitleTxt == null || ProgressTrack == null || ProgressFill == null) return;
            float progress = model?.Progress ?? 0f;
            TitleTxt.text = model?.Stage ?? "正在加载";
            TipTxt.text = model?.Tip ?? "";
            PercentTxt.text = Mathf.RoundToInt(progress * 100f) + "%";
            ProgressFill.width = ProgressTrack.width * progress;
        }

        /// <summary>按覆盖方式缩放布局，保证背景不露出屏幕外的空白区域。</summary>
        private void ResizeLayout()
        {
            float scale = Mathf.Max(_view.width / 1920f, _view.height / 1080f);
            Layout.SetScale(scale, scale);
            Layout.SetXY((_view.width - 1920f * scale) / 2, (_view.height - 1080f * scale) / 2);
        }

        public override void OnRelease()
        {
            _view?.onSizeChanged.Remove(ResizeLayout);
            OnChanged = null;
            Data = null;
            Layout = null;
            ProgressTrack = null;
            ProgressFill = null;
            TitleTxt = null;
            PercentTxt = null;
            TipTxt = null;
            base.OnRelease();
        }
    }
}
