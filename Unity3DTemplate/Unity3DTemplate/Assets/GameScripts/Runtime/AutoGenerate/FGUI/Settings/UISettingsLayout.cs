/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Settings
{
    public partial class UISettingsLayout : GComponent
    {
        public GGraph m_panelBg;
        public GTextField m_headingTxt;
        public GGraph m_headerDivider;
        public UISettingsForm m_content;
        public GButton m_closeBtn;
        public const string URL = "ui://sett2611r00014";

        public static UISettingsLayout CreateInstance()
        {
            return (UISettingsLayout)UIPackage.CreateObject("Settings", "SettingsLayout");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_panelBg = (GGraph)GetChildAt(0);
            m_headingTxt = (GTextField)GetChildAt(1);
            m_headerDivider = (GGraph)GetChildAt(2);
            m_content = (UISettingsForm)GetChildAt(3);
            m_closeBtn = (GButton)GetChildAt(4);
        }
    }
}