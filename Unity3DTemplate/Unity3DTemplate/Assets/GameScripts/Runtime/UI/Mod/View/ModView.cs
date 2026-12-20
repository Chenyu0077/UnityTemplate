using System;
using FairyGUI;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    /// <summary>
    /// MOD 面板的组件绑定、列表展示与布局适配。
    /// </summary>
    public sealed class ModView : BaseView
    {
        private GComponent _layout;
        private GComponent _content;

        /// <summary>
        /// MOD 面板沿用窗口层，覆盖主菜单。
        /// </summary>
        public override EUILayer LayerType => EUILayer.Window_Layer;

        /// <summary>
        /// 同时只显示一个 MOD 面板。
        /// </summary>
        public override bool IsSingleton => true;

        /// <summary>
        /// 关闭当前 MOD 面板的按钮。
        /// </summary>
        public GButton CloseBtn { get; private set; }
        public GList ModList { get; private set; }
        public GButton RefreshBtn { get; private set; }
        public GButton OpenFolderBtn { get; private set; }

        public override void Initialize()
        {
            base.Initialize();
            _pkgName = "Mod";
            _resName = "ModView";
            ModelType = typeof(ModModel);
            ControllerType = typeof(ModController);
            CanRemoved = false;
        }

        public override void OnComplete()
        {
            base.OnComplete();
            _layout = _view.GetChild("layout").asCom;
            _content = _layout.GetChild("content").asCom;
            CloseBtn = _layout.GetChild("closeBtn").asButton;
            ModList = _content.GetChild("modList").asList;
            RefreshBtn = _content.GetChild("refreshBtn").asButton;
            OpenFolderBtn = _content.GetChild("openFolderBtn").asButton;
            _view.SetSize(GRoot.inst.width, GRoot.inst.height);
            _view.AddRelation(GRoot.inst, RelationType.Size);
            _view.onSizeChanged.Add(ResizeLayout);
            ResizeLayout();
        }

        public void Refresh(ModModel model)
        {
            ModList.RemoveChildrenToPool();
            foreach (var mod in model.Mods)
            {
                var row = ModList.AddItemFromPool().asButton;
                row.title = mod.name;
            }
            ModList.selectedIndex = model.SelectedIndex;
            RefreshSelection(model);
            ModList.scrollPane?.ScrollTop();
            _content.GetChild("emptyStateTxt").visible = model.Mods.Count == 0;
            _content.GetChild("modCountTxt").text = "本地目录 · " + model.Mods.Count + " 个 MOD";
            _content.GetChild("noticeTxt").text = model.Notice;
        }

        /// <summary>
        /// 更新右侧详情；长介绍可独立滚动，切换时从顶部开始。
        /// </summary>
        public void RefreshSelection(ModModel model)
        {
            var mod = model.SelectedIndex >= 0 && model.SelectedIndex < model.Mods.Count
                ? model.Mods[model.SelectedIndex] : null;
            _content.GetChild("modNameTxt").text = mod?.name ?? "选择一个 MOD";
            _content.GetChild("modVersionTxt").text = mod == null ? "版本 —" : "版本 " + (string.IsNullOrEmpty(mod.version) ? "未声明" : mod.version);
            _content.GetChild("modAuthorTxt").text = "作者 " + (string.IsNullOrEmpty(mod?.author) ? "未声明" : mod.author);
            var panel = _content.GetChild("descriptionPanel").asCom;
            var description = panel.GetChild("descriptionTxt").asTextField;
            description.autoSize = AutoSizeType.Height;
            description.text = mod == null ? "从左侧选择 MOD 查看介绍。" : string.IsNullOrWhiteSpace(mod.description) ? "暂无介绍" : mod.description;
            panel.scrollPane?.ScrollTop();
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
            ModList = null;
            RefreshBtn = OpenFolderBtn = null;
            base.OnRelease();
        }
    }
}
