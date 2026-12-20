/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Common
{
    public partial class UIDropdownSelector : GComboBox
    {
        public GGraph m_selectorBg;
        public GTextField m_dropdownArrowTxt;
        public const string URL = "ui://f70pfjtkr00005";

        public static UIDropdownSelector CreateInstance()
        {
            return (UIDropdownSelector)UIPackage.CreateObject("Common", "DropdownSelector");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_selectorBg = (GGraph)GetChildAt(0);
            m_dropdownArrowTxt = (GTextField)GetChildAt(2);
        }
    }
}