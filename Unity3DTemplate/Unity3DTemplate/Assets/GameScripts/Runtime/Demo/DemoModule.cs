using System;
using System.Collections.Generic;
using GameScripts.AutoGenerate.Tables.demo;
using GameScripts.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;
using YooAsset;
using ZEngine.Core;
using ZEngine.Manager.Resource;

namespace GameScripts.Demo
{
    /// <summary>
    /// 示例内容模块：演示「Luban 导表 → YooAsset 读取 → 强类型表对象」的最小链路。
    /// <para>表源在 <c>Assets/DataTables/Data/#demo.item.xlsx</c>，导出到
    /// <c>Assets/GameAssets/Configs/Json/demo_tbitem.json</c>，生成类型在
    /// <c>Runtime/AutoGenerate/Tables/demo</c>。改表后运行 <c>Assets/DataTables/gen.bat</c>。</para>
    /// <para>资源缺失只记录警告，不阻塞启动；模板场景仍可运行。</para>
    /// </summary>
    public sealed class DemoModule : GameModule
    {
        /// <summary>YooAsset location（不带扩展名）。</summary>
        public const string TableLocation = AssetPaths.Config_Json + "demo_tbitem";

        private readonly List<item> _items = new List<item>();
        private AssetHandle _handle;

        /// <summary>示例表数据；未加载或加载失败时为空。</summary>
        public IReadOnlyList<item> Items => _items;

        /// <summary>晚于输入（-1000），早于场景内容。</summary>
        public override int Priority => 10;

        public override void Initialize() => Load();

        /// <summary>重新读取示例表；资源或 JSON 损坏时保留空列表并记录原因。</summary>
        public void Load()
        {
            _items.Clear();
            if (!ZEngineMain.Contains(typeof(ResourceManager)))
            {
                GameLog.Warning("[Demo] ResourceManager 未就绪，跳过示例表。");
                return;
            }

            try
            {
                _handle = ResourceManager.Instance.LoadAssetSync<TextAsset>(TableLocation);
                if (!(_handle.AssetObject is TextAsset text) || string.IsNullOrEmpty(text.text))
                {
                    GameLog.Warning("[Demo] 示例表为空或类型不是 TextAsset：" + TableLocation);
                    return;
                }

                var table = new Tbitem(JArray.Parse(text.text));
                _items.AddRange(table.DataList);
                GameLog.Info($"[Demo] 已加载示例表 {_items.Count} 行。");
            }
            catch (Exception error)
            {
                GameLog.Warning("[Demo] 示例表加载失败：" + TableLocation + "，" + error.Message);
            }
        }

        public override void Reset() => _items.Clear();

        public override void Dispose()
        {
            _items.Clear();
            _handle?.Release();
            _handle = null;
        }
    }
}
