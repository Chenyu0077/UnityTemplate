using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    /// <summary>
    /// 过场界面的数据绑定：模型变化时刷新标题、提示和进度条。
    /// 面板不接受输入，遮罩只负责阻止点击穿透到底层界面。
    /// </summary>
    public sealed class LoadingController : BaseController
    {
        private LoadingView view;
        private LoadingModel model;

        public override void Initialize()
        {
            base.Initialize();
            view = (LoadingView)_view;
            view.OnChanged += DataChanged;
            DataChanged(_view.Data);
        }

        private void DataChanged(BaseModel data)
        {
            if (model != null) model.Changed -= Refresh;
            _model = data;
            model = data as LoadingModel;
            if (model != null) model.Changed += Refresh;
            Refresh();
        }

        private void Refresh() => view.Refresh(model);

        public override void OnRelease()
        {
            if (view != null) view.OnChanged -= DataChanged;
            if (model != null) model.Changed -= Refresh;
            view = null;
            model = null;
            base.OnRelease();
        }
    }
}
