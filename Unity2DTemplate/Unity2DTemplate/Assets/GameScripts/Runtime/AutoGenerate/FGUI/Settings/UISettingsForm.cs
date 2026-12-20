/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Settings
{
    public partial class UISettingsForm : GComponent
    {
        public GTextField m_sectionTitleTxt;
        public GTextField m_masterVolLabel;
        public GTextField m_masterVolHintTxt;
        public GGraph m_masterVolDivider;
        public GTextField m_displayModeLabel;
        public GTextField m_displayModeHintTxt;
        public GGraph m_displayModeDivider;
        public GTextField m_frameRateLabel;
        public GTextField m_frameRateHintTxt;
        public GGraph m_frameRateDivider;
        public GSlider m_masterVolSlider;
        public GTextField m_masterVolValueTxt;
        public GComboBox m_displayModeDropdown;
        public GComboBox m_frameRateDropdown;
        public GTextField m_saveHintTxt;
        public const string URL = "ui://sett2611r00013";

        public static UISettingsForm CreateInstance()
        {
            return (UISettingsForm)UIPackage.CreateObject("Settings", "SettingsForm");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_sectionTitleTxt = (GTextField)GetChildAt(0);
            m_masterVolLabel = (GTextField)GetChildAt(1);
            m_masterVolHintTxt = (GTextField)GetChildAt(2);
            m_masterVolDivider = (GGraph)GetChildAt(3);
            m_displayModeLabel = (GTextField)GetChildAt(4);
            m_displayModeHintTxt = (GTextField)GetChildAt(5);
            m_displayModeDivider = (GGraph)GetChildAt(6);
            m_frameRateLabel = (GTextField)GetChildAt(7);
            m_frameRateHintTxt = (GTextField)GetChildAt(8);
            m_frameRateDivider = (GGraph)GetChildAt(9);
            m_masterVolSlider = (GSlider)GetChildAt(10);
            m_masterVolValueTxt = (GTextField)GetChildAt(11);
            m_displayModeDropdown = (GComboBox)GetChildAt(12);
            m_frameRateDropdown = (GComboBox)GetChildAt(13);
            m_saveHintTxt = (GTextField)GetChildAt(14);
        }
    }
}