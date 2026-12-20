using System.Collections.Generic;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    public sealed class ModModel : BaseModel
    {
        public const string DefaultNotice = "当前菜单仅浏览本地 MOD 信息；运行时加载尚未接入菜单。";
        private readonly List<LocalModInfoModel> _mods = new List<LocalModInfoModel>();
        public IReadOnlyList<LocalModInfoModel> Mods => _mods;
        public string Notice { get; set; } = DefaultNotice;

        /// <summary>
        /// 当前选择的本地 MOD 索引；空列表使用 -1。
        /// </summary>
        public int SelectedIndex { get; set; } = -1;

        public override void Initialize() => Reload();

        public void Reload(string directory = null)
        {
            string selectedId = SelectedIndex >= 0 && SelectedIndex < _mods.Count ? _mods[SelectedIndex].id : null;
            var mods = LocalModCatalogModel.Read(directory ?? LocalModCatalogModel.DirectoryPath, out string error);
            _mods.Clear();
            _mods.AddRange(mods);
            SelectedIndex = _mods.FindIndex(mod => mod.id == selectedId);
            if (SelectedIndex < 0 && _mods.Count > 0) SelectedIndex = 0;
            Notice = string.IsNullOrEmpty(error) ? DefaultNotice : "部分 MOD 信息读取失败：\n" + error.Trim();
        }

        public override void OnRelease()
        {
            _mods.Clear();
            SelectedIndex = -1;
            Notice = DefaultNotice;
        }
    }
}
