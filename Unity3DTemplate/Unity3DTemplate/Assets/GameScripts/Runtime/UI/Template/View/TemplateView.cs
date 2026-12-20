using System;
using FairyGUI;
using GameScripts.Generate.FGUI.Template;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    /// <summary>
    /// 模板面板的显示层。
    /// <para>只负责节点绑定、布局和视觉刷新，不发业务请求、不保存业务数据、不绑定交互事件。</para>
    /// <para>生成的 <see cref="UITemplateView"/> 在 <c>FGUIBinder.BindAll()</c> 后由
    /// <c>UIPackage.CreateObject</c> 创建，因此 <see cref="_view"/> 的实际类型就是它。</para>
    /// </summary>
    public sealed class TemplateView : BaseView
    {
        /// <summary>模态窗口层；HUD、非模态浮层应改用对应层，不要照抄。</summary>
        public override EUILayer LayerType => EUILayer.Window_Layer;

        /// <summary>默认单例；需要多实例（提示框、物品详情等）时改为 false，并用 view.ID 精确关闭。</summary>
        public override bool IsSingleton => true;

        /// <summary>列表面板；由 Controller 绑定点击事件。</summary>
        public GList ItemList { get; private set; }

        /// <summary>确认按钮；由 Controller 绑定点击事件。</summary>
        public GButton ConfirmBtn { get; private set; }

        /// <summary>取消按钮；由 Controller 绑定点击事件。</summary>
        public GButton CancelBtn { get; private set; }

        /// <summary>关闭按钮；由 Controller 绑定点击事件。</summary>
        public GButton CloseBtn { get; private set; }

        /// <summary>生成的根组件；未完成 Binder 注册时为 null。</summary>
        private UITemplateView Typed => _view as UITemplateView;

        /// <summary>生成的面板组件；只在 View 内部使用。</summary>
        private UITemplatePanel Panel => Typed?.m_panel;

        public override void Initialize()
        {
            base.Initialize();
            _pkgName = "Template";
            _resName = "TemplateView";
            ModelType = typeof(TemplateModel);
            ControllerType = typeof(TemplateController);
            // 关闭由 UIManager/业务流程决定，模板不开放“自动移除”。
            CanRemoved = false;
        }

        public override void OnComplete()
        {
            base.OnComplete();

            var typed = Typed;
            if (typed == null)
                throw new InvalidOperationException(
                    "TemplateView 未注册生成类型，请在启动时调用 GameScripts.UI.FGUIBinder.BindAll()。");

            var panel = typed.m_panel;
            if (panel == null)
                throw new InvalidOperationException("TemplateView 缺少 panel 实例，请检查 TemplateView.xml。");

            ItemList = panel.m_itemList;
            ConfirmBtn = panel.m_confirmBtn;
            CancelBtn = panel.m_cancelBtn;
            CloseBtn = panel.m_closeBtn;
            if (ItemList == null || ConfirmBtn == null || CancelBtn == null || CloseBtn == null)
                throw new InvalidOperationException(
                    "TemplateView 节点绑定失败：请检查 itemList/confirmBtn/cancelBtn/closeBtn 的节点名。");

            // 条目的视觉渲染属于 View；点击与业务请求由 Controller 负责。
            ItemList.itemRenderer = RenderItem;

            // 全屏根 + 居中卡片：模板的适配策略。HUD/边缘布局不要照抄。
            _view.SetSize(GRoot.inst.width, GRoot.inst.height);
            _view.AddRelation(GRoot.inst, RelationType.Size);
        }

        /// <summary>按 Model 刷新列表、空状态、按钮可用性和状态文案。</summary>
        public void Refresh(TemplateModel model)
        {
            var panel = Panel;
            if (panel == null || model == null) return;

            panel.m_itemList.numItems = model.Items.Count;
            panel.m_itemList.selectedIndex = model.SelectedIndex;
            // 0 = list，1 = empty，由 FGUI 控制器切换。
            panel.m_mode.selectedIndex = model.Items.Count == 0 ? 1 : 0;
            panel.m_countTxt.text = model.Status;
            ConfirmBtn.enabled = !model.IsBusy && model.SelectedIndex >= 0;
            CancelBtn.enabled = !model.IsBusy;
            CloseBtn.enabled = !model.IsBusy;
        }

        private void RenderItem(int index, GObject obj)
        {
            if (!(Data is TemplateModel model) || index < 0 || index >= model.Items.Count) return;
            if (!(obj is UITemplateListItem item)) return;

            var data = model.Items[index];
            item.title = data.Title;
            item.m_subtitleTxt.text = data.Description;
        }

        public override void OnRelease()
        {
            if (ItemList != null) ItemList.itemRenderer = null;

            ItemList = null;
            ConfirmBtn = null;
            CancelBtn = null;
            CloseBtn = null;
            base.OnRelease();
        }
    }
}
