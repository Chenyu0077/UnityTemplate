/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Common
{
    public partial class UIMenuBtn : GButton
    {
        public GGraph m_normalBg;
        public GGraph m_selectedBg;
        public GGraph m_hoverBg;
        public GGraph m_disabledBg;
        public const string URL = "ui://f70pfjtkr00000";

        public static UIMenuBtn CreateInstance()
        {
            return (UIMenuBtn)UIPackage.CreateObject("Common", "MenuBtn");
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