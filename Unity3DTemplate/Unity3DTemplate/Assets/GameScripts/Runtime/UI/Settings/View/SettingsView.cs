using System;
using FairyGUI;
using UnityEngine;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    /// <summary>
    /// 设置面板的组件绑定、数据显示与布局适配。
    /// </summary>
    public sealed class SettingsView : BaseView
    {
        private GComponent _layout;
        private GComponent _content;

        /// <summary>
        /// 设置面板沿用窗口层，覆盖主菜单。
        /// </summary>
        public override EUILayer LayerType => EUILayer.Window_Layer;

        /// <summary>
        /// 同时只显示一个设置面板。
        /// </summary>
        public override bool IsSingleton => true;

        /// <summary>
        /// 关闭当前设置面板的按钮。
        /// </summary>
        public GButton CloseBtn { get; private set; }
        /// <summary>
        /// 游戏主音量滑条。
        /// </summary>
        public GSlider MasterVolSlider { get; private set; }
        /// <summary>
        /// 全屏和窗口显示模式选择。
        /// </summary>
        public GComboBox DisplayModeDropdown { get; private set; }
        /// <summary>
        /// 帧率上限选择，与 SettingsModel.FrameRates 的顺序一致。
        /// </summary>
        public GComboBox FrameRateDropdown { get; private set; }

        public override void Initialize()
        {
            base.Initialize();
            _pkgName = "Settings";
            _resName = "SettingsView";
            ModelType = typeof(SettingsModel);
            ControllerType = typeof(SettingsController);
            CanRemoved = false;
        }

        public override void OnComplete()
        {
            base.OnComplete();
            _layout = _view.GetChild("layout").asCom;
            _content = _layout.GetChild("content").asCom;
            CloseBtn = _layout.GetChild("closeBtn").asButton;
            MasterVolSlider = _content.GetChild("masterVolSlider").asSlider;
            DisplayModeDropdown = _content.GetChild("displayModeDropdown").asComboBox;
            FrameRateDropdown = _content.GetChild("frameRateDropdown").asComboBox;
            _view.SetSize(GRoot.inst.width, GRoot.inst.height);
            _view.AddRelation(GRoot.inst, RelationType.Size);
            _view.onSizeChanged.Add(ResizeLayout);
            ResizeLayout();
        }

        public void Refresh(SettingsModel model)
        {
            MasterVolSlider.value = model.Volume * 100;
            _content.GetChild("masterVolValueTxt").text = Mathf.RoundToInt(model.Volume * 100) + "%";
            DisplayModeDropdown.selectedIndex = model.Fullscreen ? 0 : 1;
            FrameRateDropdown.selectedIndex = Array.IndexOf(SettingsModel.FrameRates, model.FrameRate);
        }

        private void ResizeLayout()
        {
            // 现有源组件使用固定设计画布，保持其等比居中以兼容既有发布资源。
            float scale = Math.Min(_view.width / 1920f, _view.height / 1080f);
            _layout.SetScale(scale, scale);
            _layout.SetXY((_view.width - 1920f * scale) / 2, (_view.height - 1080f * scale) / 2);
        }

        public override void OnRelease()
        {
            _view?.onSizeChanged.Remove(ResizeLayout);
            OnChanged = null;
            Data = null;
            _layout = _content = null;
            CloseBtn = null;
            MasterVolSlider = null;
            DisplayModeDropdown = FrameRateDropdown = null;
            base.OnRelease();
        }
    }
}
