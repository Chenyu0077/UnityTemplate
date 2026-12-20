using System;
using FairyGUI;
using GameScripts.Modules.Input;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    /// <summary>
    /// 模板面板的交互层。
    /// <para>负责绑定 View 暴露的节点事件、订阅 Model 变化、驱动刷新，以及把用户操作转成请求。</para>
    /// <para>不复制业务规则；真实模块应把确认请求交给对应业务系统处理。</para>
    /// </summary>
    public sealed class TemplateController : BaseController
    {
        private TemplateView _templateView;
        private TemplateModel _templateModel;
        private GameInput _input;
        private IDisposable _inputScope;

        public override void Initialize()
        {
            base.Initialize();

            _templateView = _view as TemplateView
                ?? throw new InvalidOperationException("TemplateController 需要 TemplateView。");

            _templateView.ItemList.onClickItem.Add(OnItemClicked);
            _templateView.ConfirmBtn.onClick.Add(OnConfirmClicked);
            _templateView.CancelBtn.onClick.Add(OnCancelClicked);
            _templateView.CloseBtn.onClick.Add(OnCloseClicked);
            _view.OnChanged += OnDataChanged;

            // Controller 初始化晚于 View.OnComplete，这里主动完成首帧刷新。
            OnDataChanged(_view.Data);
        }

        /// <summary>Data 引用变化时重新订阅并刷新；字段修改依赖 Model.Changed。</summary>
        private void OnDataChanged(BaseModel data)
        {
            if (_templateModel != null)
            {
                _templateModel.Changed -= OnModelChanged;
                _templateModel.ConfirmRequested -= OnConfirmRequested;
                _templateModel.CloseRequested -= OnCloseRequested;
            }

            _model = data;
            _templateModel = data as TemplateModel;

            if (_templateModel != null)
            {
                _templateModel.Changed += OnModelChanged;
                _templateModel.ConfirmRequested += OnConfirmRequested;
                _templateModel.CloseRequested += OnCloseRequested;
            }

            RefreshView();
        }

        private void OnModelChanged()
        {
            RefreshView();
        }

        private void RefreshView()
        {
            if (_templateModel != null && _templateView != null)
                _templateView.Refresh(_templateModel);
        }

        private void OnItemClicked(EventContext context)
        {
            if (_templateView == null) return;
            _templateModel?.Select(_templateView.ItemList.selectedIndex);
        }

        private void OnConfirmClicked(EventContext context)
        {
            _templateModel?.RequestConfirm();
        }

        private void OnCancelClicked(EventContext context)
        {
            _templateModel?.RequestClose();
        }

        private void OnCloseClicked(EventContext context)
        {
            _templateModel?.RequestClose();
        }

        /// <summary>模板不包含业务逻辑，这里只更新状态文案；真实模块应调用业务系统。</summary>
        private void OnConfirmRequested(int index)
        {
            if (_templateModel == null) return;
            _templateModel.SetStatus($"已确认第 {index + 1} 项（模板示例，无业务处理）。");
        }

        /// <summary>Model 只发关闭请求，真正关闭交给 UIManager。</summary>
        private void OnCloseRequested()
        {
            if (_view != null)
                UIManager.Instance.CloseView(_view.ID);
        }

        /// <summary>模态面板才占用 Menu；HUD、非模态浮层不要照抄这里的输入块。</summary>
        public override void OnUpdate()
        {
            RefreshInputScope();
        }

        /// <summary>仅当面板位于其父节点最上层时占用菜单输入；关闭或切走后释放租约。</summary>
        private void RefreshInputScope()
        {
            var input = GameInput.Current;
            var root = _templateView?.GetView();
            bool active = _templateModel != null
                && root != null
                && root.visible
                && root.parent != null
                && root.parent.GetChildIndex(root) == root.parent.numChildren - 1;

            if (!active || !ReferenceEquals(_input, input))
            {
                _inputScope?.Dispose();
                _inputScope = null;
                _input = input;
            }

            if (active && input != null && _inputScope == null)
                _inputScope = input.Block(InputContext.Menu, OnInputAction);
        }

        private void OnInputAction(InputActionId action)
        {
            if (_templateModel == null || _templateModel.IsBusy) return;

            if (action == InputActionId.Cancel)
                _templateModel.RequestClose();
            else if (action == InputActionId.Confirm)
                _templateModel.RequestConfirm();
        }

        public override void OnRelease()
        {
            _inputScope?.Dispose();
            _inputScope = null;
            _input = null;

            if (_templateModel != null)
            {
                _templateModel.Changed -= OnModelChanged;
                _templateModel.ConfirmRequested -= OnConfirmRequested;
                _templateModel.CloseRequested -= OnCloseRequested;
            }

            if (_templateView != null)
            {
                _templateView.ItemList.onClickItem.Remove(OnItemClicked);
                _templateView.ConfirmBtn.onClick.Remove(OnConfirmClicked);
                _templateView.CancelBtn.onClick.Remove(OnCancelClicked);
                _templateView.CloseBtn.onClick.Remove(OnCloseClicked);
            }

            if (_view != null) _view.OnChanged -= OnDataChanged;

            _templateView = null;
            _templateModel = null;
            base.OnRelease();
        }
    }
}
