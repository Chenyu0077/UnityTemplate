using System;
using FairyGUI;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    /// <summary>
    /// 主页面的场景背景占位、左侧菜单和确认对话框。
    /// </summary>
    public sealed class MainMenuView : BaseView
    {
        public override EUILayer LayerType => EUILayer.Window_Layer;
        public override bool IsSingleton => true;
        public GComponent Layout { get; private set; }
        public GComponent ConfirmDialog { get; private set; }
        public GButton StartBtn { get; private set; }
        public GButton ContinueBtn { get; private set; }
        public GButton SettingsBtn { get; private set; }
        public GButton ModsBtn { get; private set; }
        public GButton QuitBtn { get; private set; }
        public GButton ConfirmBtn { get; private set; }
        public GButton CancelBtn { get; private set; }
        private FairyGUI.Controller _sessionStateController;
        private GButton[] _navigationBtns;

        public override void Initialize()
        {
            base.Initialize();
            _pkgName = "MainMenu";
            _resName = "MainMenuView";
            ModelType = typeof(MainModel);
            ControllerType = typeof(MainController);
            CanRemoved = false;
        }

        public override void OnComplete()
        {
            base.OnComplete();
            Layout = _view.GetChild("layout").asCom;
            ConfirmDialog = _view.GetChild("confirmDialog").asCom;
            StartBtn = Layout.GetChild("startBtn").asButton;
            ContinueBtn = Layout.GetChild("continueBtn").asButton;
            SettingsBtn = Layout.GetChild("settingsBtn").asButton;
            ModsBtn = Layout.GetChild("modsBtn").asButton;
            QuitBtn = Layout.GetChild("quitBtn").asButton;
            ConfirmBtn = ConfirmDialog.GetChild("confirmBtn").asButton;
            CancelBtn = ConfirmDialog.GetChild("cancelBtn").asButton;
            _sessionStateController = Layout.GetController("sessionState");
            _navigationBtns = new[] { StartBtn, ContinueBtn, SettingsBtn, ModsBtn, QuitBtn };
            _view.SetSize(GRoot.inst.width, GRoot.inst.height);
            _view.AddRelation(GRoot.inst, RelationType.Size);
            _view.onSizeChanged.Add(ResizeLayout);
            ResizeLayout();
        }

        public void Refresh(MainModel model)
        {
            StartBtn.title = "进入游戏";
            _sessionStateController.selectedIndex = model.CanContinue ? 1 : 0;
            StartBtn.visible = !model.IsInGame;
            ContinueBtn.visible = model.CanContinue;
            ContinueBtn.title = "继续游戏";
            Layout.GetChild("statusTxt").text = model.Status;
            foreach (var button in _navigationBtns) button.enabled = !model.IsBusy;
            bool confirm = model.Page == MainPage.NewGame || model.Page == MainPage.Quit;
            ConfirmDialog.visible = confirm;
            Layout.touchable = !model.IsBusy && !confirm;
            ConfirmDialog.touchable = !model.IsBusy;
            ConfirmDialog.GetChild("titleTxt").text = model.Page == MainPage.NewGame ? "开始新的旅程？" : "退出游戏？";
            ConfirmDialog.GetChild("messageTxt").text = model.Page == MainPage.NewGame
                ? "当前场景进度将被重置。\n这不会删除已有存档。"
                : "即将关闭游戏。\n当前未保存的场景进度不会保留。";
        }

        private void ResizeLayout()
        {
            float scale = Math.Min(_view.width / 1920f, _view.height / 1080f);
            Layout.SetScale(scale, scale);
            Layout.SetXY((_view.width - 1920f * scale) / 2, (_view.height - 1080f * scale) / 2);
            ConfirmDialog.SetScale(scale, scale);
            ConfirmDialog.SetXY(Layout.x, Layout.y);
        }

        public override void OnRelease()
        {
            _view?.onSizeChanged.Remove(ResizeLayout);
            OnChanged = null;
            Data = null;
            Layout = ConfirmDialog = null;
            StartBtn = ContinueBtn = SettingsBtn = ModsBtn = QuitBtn = null;
            ConfirmBtn = CancelBtn = null;
            _sessionStateController = null;
            _navigationBtns = null;
            base.OnRelease();
        }
    }
}
