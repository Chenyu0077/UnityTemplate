using System;
using System.IO;
using FairyGUI;
using GameScripts.Modules.Input;
using UnityEngine;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    public sealed class ModController : BaseController
    {
        private ModView _modView;
        private ModModel _modModel;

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
            _modView = _view as ModView ?? throw new InvalidOperationException("ModController 需要 ModView。");
            _modView.CloseBtn.onClick.Add(OnCloseBtnEvent);
            _modView.RefreshBtn.onClick.Add(OnRefreshBtnEvent);
            _modView.OpenFolderBtn.onClick.Add(OnFolderBtnEvent);
            _modView.ModList.onClickItem.Add(OnSelectMod);
            _view.OnChanged += DataChanged;
            DataChanged(_view.Data);
            OnUpdate();
        }

        private void DataChanged(BaseModel data)
        {
            _model = data;
            _modModel = data as ModModel;
            if (_modModel != null) _modView.Refresh(_modModel);
        }

        private void OnSelectMod(EventContext context)
        {
            if (_modModel == null) return;
            _modModel.SelectedIndex = _modView.ModList.selectedIndex;
            _modView.RefreshSelection(_modModel);
        }

        private void OnCloseBtnEvent(EventContext context) => UIManager.Instance.CloseView(_view.ID);

        private void OnRefreshBtnEvent(EventContext context)
        {
            if (_modModel == null) return;
            _modModel.Reload();
            _modView.Refresh(_modModel);
        }

        private void OnFolderBtnEvent(EventContext context)
        {
            if (_modModel == null) return;
            try
            {
                Directory.CreateDirectory(LocalModCatalogModel.DirectoryPath);
                Application.OpenURL(new Uri(LocalModCatalogModel.DirectoryPath).AbsoluteUri);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                _modModel.Notice = "无法打开 MOD 目录：" + error.Message;
                _modView.Refresh(_modModel);
            }
        }

        public override void OnRelease()
        {
            _inputScope?.Dispose();
            _inputScope = null;
            _input = null;
            if (_modView != null)
            {
                _modView.CloseBtn.onClick.Remove(OnCloseBtnEvent);
                _modView.RefreshBtn.onClick.Remove(OnRefreshBtnEvent);
                _modView.OpenFolderBtn.onClick.Remove(OnFolderBtnEvent);
                _modView.ModList.onClickItem.Remove(OnSelectMod);
                _modView.OnChanged -= DataChanged;
            }
            _modView = null;
            _modModel = null;
            base.OnRelease();
        }
    }
}
