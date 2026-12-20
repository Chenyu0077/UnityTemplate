/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Template
{
    public partial class UITemplateButton : GButton
    {
        public GGraph m_normalBg;
        public GGraph m_selectedBg;
        public GGraph m_hoverBg;
        public GGraph m_disabledBg;
        public const string URL = "ui://tmpl2611r00001";

        public static UITemplateButton CreateInstance()
        {
            return (UITemplateButton)UIPackage.CreateObject("Template", "TemplateButton");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_normalBg = (GGraph)GetChildAt(0);
            m_selectedBg = (GGraph)GetChildAt(1);
            m_hoverBg = (GGraph)GetChildAt(2);
            m_disabledBg = (GGraph)GetChildAt(3);
        }
    }
}