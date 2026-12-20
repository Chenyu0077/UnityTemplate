using System;
using System.Collections.Generic;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    /// <summary>
    /// 模板面板的示例入口，仅用于演示和验收。
    /// 接入真实业务后应删除，改由对应模块或流程节点打开。
    /// </summary>
    public static class TemplateDemo
    {
        /// <summary>用默认示例数据打开模板面板。</summary>
        public static TemplateView Open() => Open(null);

        /// <summary>用调用方数据打开模板面板；items 为空时显示空状态页。</summary>
        public static TemplateView Open(IReadOnlyList<TemplateItemData> items)
        {
            var ui = UIManager.Instance;
            if (ui == null)
                throw new InvalidOperationException("UIManager 尚未创建，无法打开模板面板。");

            var view = ui.GetView<TemplateView>();
            if (view != null) return view;

            var model = new TemplateModel();
            model.SetItems(items ?? DefaultItems());
            return ui.OpenViewSync<TemplateView>(model);
        }

        private static IReadOnlyList<TemplateItemData> DefaultItems() => new[]
        {
            new TemplateItemData("开始新的旅程", "从零开始一局新的游戏。"),
            new TemplateItemData("继续游戏", "读取最近的存档继续。"),
            new TemplateItemData("打开设置", "调整音量、显示模式和帧率。"),
        };
    }
}
