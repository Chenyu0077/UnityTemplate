using UnityEditor;
using UnityEngine;

namespace GameScripts.Editor
{
    /// <summary>
    /// 通用工具面板窗口：目前只保留 MVC 脚本生成。
    /// <para>美术切图/渲染排序等工具与具体素材管线绑定，模板不内置。</para>
    /// </summary>
    public class ToolsPanelWindow : EditorWindow
    {
        private MVCGeneratorTool _mvcGeneratorTool;

        [MenuItem("ZEngineTools/工具面板")]
        private static void OpenWindow()
        {
            var win = GetWindow<ToolsPanelWindow>("工具面板");
            win.minSize = new Vector2(420, 300);
            win.Show();
        }

        private void OnEnable()
        {
            _mvcGeneratorTool = new MVCGeneratorTool();
        }

        private void OnGUI()
        {
            GUILayout.Space(8);
            _mvcGeneratorTool.OnGUI();
        }
    }
}
