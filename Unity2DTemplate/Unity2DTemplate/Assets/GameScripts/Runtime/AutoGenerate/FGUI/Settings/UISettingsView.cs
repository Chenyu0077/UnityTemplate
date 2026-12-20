/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Settings
{
    public partial class UISettingsView : GComponent
    {
        public GGraph m_modalShield;
        public UISettingsLayout m_layout;
        public const string URL = "ui://sett2611r00015";

        public static UISettingsView CreateInstance()
        {
            return (UISettingsView)UIPackage.CreateObject("Settings", "SettingsView");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_modalShield = (GGraph)GetChildAt(0);
            m_layout = (UISettingsLayout)GetChildAt(1);
        }
    }
}