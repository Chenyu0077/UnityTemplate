using System;
using FairyGUI;
using GameScripts.Modules.Input;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    public sealed class SettingsController : BaseController
    {
        private SettingsView _settingsView;
        private SettingsModel _settingsModel;

        private GameInput _input;
        private IDisposable _inputScope;

        public override void OnUpdate()
        {
            var input = GameInput.Current;
            var root = _view?.GetView();
            bool active = root != null && root.visible && root.parent != null
                && root.parent.GetChildIndex(root) == root.parent.numChildren - 1;
            if (!active || !ReferenceEquals(input, _input))
            {
                _inputScope?.Dispose();
                _inputScope = null;
                _input = input;
            }
            if (active && input != null && _inputScope == null)
                _inputScope = input.Block(InputContext.Menu, action =>
                {
                    if (action == InputActionId.Cancel) UIManager.Instance.CloseView(_view.ID);
                });
        }

        public override void Initialize()
        {
            base.Initialize();
            _settingsView = _view as SettingsView ?? throw new InvalidOperationException("SettingsController 需要 SettingsView。");
            _settingsView.CloseBtn.onClick.Add(OnCloseBtnEvent);
            _settingsView.MasterVolSlider.onChanged.Add(OnVolumeChangedEvent);
            _settingsView.DisplayModeDropdown.onChanged.Add(OnFullscreenBtnEvent);
            _settingsView.FrameRateDropdown.onChanged.Add(OnFrameRateBtnEvent);
            _view.OnChanged += DataChanged;
            DataChanged(_view.Data);
            OnUpdate();
        }

        private void DataChanged(BaseModel data)
        {
            _model = data;
            _settingsModel = data as SettingsModel;
            if (_settingsModel != null) _settingsView.Refresh(_settingsModel);
        }

        private void OnCloseBtnEvent(EventContext context) => UIManager.Instance.CloseView(_view.ID);

        private void OnVolumeChangedEvent(EventContext context)
        {
            if (_settingsModel == null) return;
            _settingsModel.Volume = (float)_settingsView.MasterVolSlider.value / 100f;
            SaveSettings();
        }

        private void OnFullscreenBtnEvent(EventContext context)
        {
            if (_settingsModel == null) return;
            _settingsModel.Fullscreen = _settingsView.DisplayModeDropdown.selectedIndex == 0;
            SaveSettings();
        }

        private void OnFrameRateBtnEvent(EventContext context)
        {
            if (_settingsModel == null) return;
            int index = _settingsView.FrameRateDropdown.selectedIndex;
            if (index < 0 || index >= SettingsModel.FrameRates.Length) return;
            _settingsModel.FrameRate = SettingsModel.FrameRates[index];
            SaveSettings();
        }

        private void SaveSettings()
        {
            _settingsModel.Apply(true);
            _settingsView.Refresh(_settingsModel);
        }

        public override void OnRelease()
        {
            _inputScope?.Dispose();
            _inputScope = null;
            _input = null;
            if (_settingsView != null)
            {
                _settingsView.CloseBtn.onClick.Remove(OnCloseBtnEvent);
                _settingsView.MasterVolSlider.onChanged.Remove(OnVolumeChangedEvent);
                _settingsView.DisplayModeDropdown.onChanged.Remove(OnFullscreenBtnEvent);
                _settingsView.FrameRateDropdown.onChanged.Remove(OnFrameRateBtnEvent);
                _settingsView.OnChanged -= DataChanged;
            }
            _settingsView = null;
            _settingsModel = null;
            base.OnRelease();
        }
    }
}
