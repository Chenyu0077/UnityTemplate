/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Common
{
    public partial class UIDropdownListPopup : GComponent
    {
        public GGraph m_popupBg;
        public GList m_list;
        public const string URL = "ui://f70pfjtkr00004";

        public static UIDropdownListPopup CreateInstance()
        {
            return (UIDropdownListPopup)UIPackage.CreateObject("Common", "DropdownListPopup");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_popupBg = (GGraph)GetChildAt(0);
            m_list = (GList)GetChildAt(1);
        }
    }
}