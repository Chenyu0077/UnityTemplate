/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Template
{
    public partial class UITemplateView : GComponent
    {
        public GGraph m_modalShield;
        public UITemplatePanel m_panel;
        public const string URL = "ui://tmpl2611r00004";

        public static UITemplateView CreateInstance()
        {
            return (UITemplateView)UIPackage.CreateObject("Template", "TemplateView");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_modalShield = (GGraph)GetChildAt(0);
            m_panel = (UITemplatePanel)GetChildAt(1);
        }
    }
}