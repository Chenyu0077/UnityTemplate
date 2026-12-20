using System;
using FairyGUI;
using UnityEngine;
using GameScripts.Modules.Input;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    /// <summary>负责主菜单 UI 事件、页面切换及游戏操作的派发。</summary>
    public sealed class MainController : BaseController
    {
        private MainMenuView _mainView;
        private MainModel _mainModel;
        private GameInput _input;
        private IDisposable _inputScope;

        public override void Initialize()
        {
            base.Initialize();
            _mainView = _view as MainMenuView ?? throw new InvalidOperationException("MainController 需要 MainMenuView。");
            _mainView.StartBtn.onClick.Add(OnStartGameBtnEvent);
            _mainView.ContinueBtn.onClick.Add(OnContinueGameBtnEvent);
            _mainView.SettingsBtn.onClick.Add(OnSettingsBtnEvent);
            _mainView.ModsBtn.onClick.Add(OnModsBtnEvent);
            _mainView.QuitBtn.onClick.Add(OnQuitBtnEvent);
            _mainView.ConfirmBtn.onClick.Add(OnConfirmBtnEvent);
            _mainView.CancelBtn.onClick.Add(OnBackBtnEvent);
            _view.OnChanged += DataChanged;
            DataChanged(_view.Data);
        }

        private void DataChanged(BaseModel data)
        {
            _model = data;
            _mainModel = data as MainModel;
            RefreshView();
        }

        private void RefreshView()
        {
            if (_mainModel != null) _mainView.Refresh(_mainModel);
            RefreshInputScope();
        }

        private void Navigate(MainPage page)
        {
            if (_mainModel == null || _mainModel.IsBusy) return;
            _mainModel.Page = page;
            RefreshView();
        }

        private void OnStartGameBtnEvent(EventContext context)
        {
            if (_mainModel == null || _mainModel.IsBusy) return;
            StartGame();
        }

        private void OnContinueGameBtnEvent(EventContext context)
        {
            if (_mainModel != null && !_mainModel.IsBusy && _mainModel.CanContinue)
                ContinueGame();
        }

        private void OnSettingsBtnEvent(EventContext context)
        {
            if (_mainModel == null || _mainModel.IsBusy) return;
            UIManager.Instance.CloseView<ModView>();
            UIManager.Instance.OpenViewSync<SettingsView>();
        }

        private void OnModsBtnEvent(EventContext context)
        {
            if (_mainModel == null || _mainModel.IsBusy) return;
            UIManager.Instance.CloseView<SettingsView>();
            UIManager.Instance.OpenViewSync<ModView>();
        }

        private void OnQuitBtnEvent(EventContext context) => Navigate(MainPage.Quit);
        private void OnBackBtnEvent(EventContext context) => Navigate(MainPage.Home);

        private void OnConfirmBtnEvent(EventContext context)
        {
            if (_mainModel == null || _mainModel.IsBusy) return;
            if (_mainModel.Page == MainPage.Quit)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        private void StartGame() => _mainModel?.RequestNewJourney();

        private void ContinueGame() => _mainModel?.RequestContinue();

        public override void OnUpdate()
        {
            RefreshInputScope();
        }

        private void RefreshInputScope()
        {
            var input = GameInput.Current;
            bool visible = _mainModel != null && _mainView?.GetView() != null && _mainView.GetView().visible
                && _mainView.GetView().parent?.GetChildIndex(_mainView.GetView()) == UIManager.Instance.GetLayer(EUILayer.Window_Layer).numChildren - 1;
            if (!visible || !ReferenceEquals(_input, input))
            {
                _inputScope?.Dispose();
                _inputScope = null;
                _input = input;
            }
            if (visible && input != null && _inputScope == null)
                _inputScope = input.Block(InputContext.Menu, OnInputAction);
        }

        private void OnInputAction(InputActionId action)
        {
            if (_mainModel == null || _mainModel.IsBusy) return;
            if (action == InputActionId.Cancel)
            {
                if (_mainModel.Page != MainPage.Home) Navigate(MainPage.Home);
                else if (_mainModel.CanContinue) ContinueGame();
            }
            else if (action == InputActionId.Confirm && _mainModel.Page == MainPage.Quit)
                OnConfirmBtnEvent(null);
        }

        public override void OnRelease()
        {
            _inputScope?.Dispose();
            _inputScope = null;
            _input = null;
            if (_mainView != null)
            {
                _mainView.StartBtn.onClick.Remove(OnStartGameBtnEvent);
                _mainView.ContinueBtn.onClick.Remove(OnContinueGameBtnEvent);
                _mainView.SettingsBtn.onClick.Remove(OnSettingsBtnEvent);
                _mainView.ModsBtn.onClick.Remove(OnModsBtnEvent);
                _mainView.QuitBtn.onClick.Remove(OnQuitBtnEvent);
                _mainView.ConfirmBtn.onClick.Remove(OnConfirmBtnEvent);
                _mainView.CancelBtn.onClick.Remove(OnBackBtnEvent);
                _mainView.OnChanged -= DataChanged;
            }
            _mainView = null;
            _mainModel = null;
            base.OnRelease();
        }
    }
}
