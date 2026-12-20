namespace GameScripts.UI
{
    /// <summary>
    /// 模板列表的一行展示数据。
    /// 只承载标题和说明，业务对象由调用方在需要时通过索引或外部映射查询。
    /// </summary>
    public readonly struct TemplateItemData
    {
        public TemplateItemData(string title, string description)
        {
            Title = title;
            Description = description;
        }

        /// <summary>条目标题，对应生成组件 <c>GButton.title</c>。</summary>
        public string Title { get; }

        /// <summary>条目说明，对应生成组件 <c>m_subtitleTxt</c>。</summary>
        public string Description { get; }
    }
}
