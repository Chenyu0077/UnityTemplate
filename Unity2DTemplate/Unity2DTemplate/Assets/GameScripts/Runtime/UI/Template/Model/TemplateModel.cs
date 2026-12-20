using System;
using System.Collections.Generic;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    /// <summary>
    /// 模板面板的界面状态。
    /// 只保存展示所需的数据和临时选择状态，不持有 FGUI 对象，也不复制业务权威数据。
    /// </summary>
    public sealed class TemplateModel : BaseModel
    {
        private readonly List<TemplateItemData> _items = new List<TemplateItemData>();

        /// <summary>当前列表数据；由业务方通过 <see cref="SetItems"/> 整体替换。</summary>
        public IReadOnlyList<TemplateItemData> Items => _items;

        /// <summary>当前选中项；-1 表示未选中。</summary>
        public int SelectedIndex { get; private set; } = -1;

        /// <summary>底部状态文案。</summary>
        public string Status { get; private set; } = "选择一条条目后确认。";

        /// <summary>忙碌状态；忙碌时禁用操作按钮。</summary>
        public bool IsBusy { get; private set; }

        /// <summary>界面数据变化；View 只依赖此事件刷新。</summary>
        public event Action Changed;

        /// <summary>用户请求确认当前选中项，参数为索引。</summary>
        public event Action<int> ConfirmRequested;

        /// <summary>用户请求关闭面板。</summary>
        public event Action CloseRequested;

        public override void Initialize()
        {
        }

        /// <summary>
        /// 整体替换列表数据；选中索引仍有效则保留，越界才清 -1。
        /// 需要“换数据即清选”时，调用方在之后显式 <see cref="Select"/>(-1)。
        /// </summary>
        public void SetItems(IEnumerable<TemplateItemData> items)
        {
            _items.Clear();
            if (items != null) _items.AddRange(items);

            if (SelectedIndex >= _items.Count) SelectedIndex = -1;
            Status = _items.Count == 0 ? "暂无可展示的条目。" : $"共 {_items.Count} 项，选择后确认。";
            Notify();
        }

        /// <summary>更新选中项；越界或重复选择会被忽略。</summary>
        public void Select(int index)
        {
            if (index < -1 || index >= _items.Count || SelectedIndex == index) return;
            SelectedIndex = index;
            Status = index < 0 ? "已取消选择。" : $"已选择：{_items[index].Title}";
            Notify();
        }

        /// <summary>更新忙碌状态和状态文案。</summary>
        public void SetBusy(bool busy, string status = null)
        {
            if (IsBusy == busy && status == null) return;
            IsBusy = busy;
            if (status != null) Status = status;
            Notify();
        }

        /// <summary>更新状态文案；相同文案不触发刷新。</summary>
        public void SetStatus(string status)
        {
            status = status ?? string.Empty;
            if (Status == status) return;
            Status = status;
            Notify();
        }

        /// <summary>派发确认请求；忙碌或未选中时不派发。</summary>
        public void RequestConfirm()
        {
            if (IsBusy || SelectedIndex < 0) return;
            ConfirmRequested?.Invoke(SelectedIndex);
        }

        /// <summary>派发关闭请求。</summary>
        public void RequestClose()
        {
            if (IsBusy) return;
            CloseRequested?.Invoke();
        }

        public override void OnRelease()
        {
            _items.Clear();
            SelectedIndex = -1;
            Status = "选择一条条目后确认。";
            IsBusy = false;
            Changed = null;
            ConfirmRequested = null;
            CloseRequested = null;
        }

        private void Notify()
        {
            Changed?.Invoke();
        }
    }
}
