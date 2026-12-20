/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Template
{
    public partial class UITemplateListItem : GButton
    {
        public GGraph m_normalBg;
        public GGraph m_hoverBg;
        public GGraph m_selectedBg;
        public GGraph m_disabledBg;
        public GTextField m_subtitleTxt;
        public const string URL = "ui://tmpl2611r00002";

        public static UITemplateListItem CreateInstance()
        {
            return (UITemplateListItem)UIPackage.CreateObject("Template", "TemplateListItem");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_normalBg = (GGraph)GetChildAt(0);
            m_hoverBg = (GGraph)GetChildAt(1);
            m_selectedBg = (GGraph)GetChildAt(2);
            m_disabledBg = (GGraph)GetChildAt(3);
            m_subtitleTxt = (GTextField)GetChildAt(5);
        }
    }
}