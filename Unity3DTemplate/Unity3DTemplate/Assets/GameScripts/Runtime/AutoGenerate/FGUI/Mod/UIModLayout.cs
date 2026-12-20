/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Mod
{
    public partial class UIModLayout : GComponent
    {
        public GGraph m_panelBg;
        public GTextField m_headingTxt;
        public GGraph m_headerDivider;
        public UIModBrowserContent m_content;
        public GButton m_closeBtn;
        public const string URL = "ui://modv2611r00011";

        public static UIModLayout CreateInstance()
        {
            return (UIModLayout)UIPackage.CreateObject("Mod", "ModLayout");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_panelBg = (GGraph)GetChildAt(0);
            m_headingTxt = (GTextField)GetChildAt(1);
            m_headerDivider = (GGraph)GetChildAt(2);
            m_content = (UIModBrowserContent)GetChildAt(3);
            m_closeBtn = (GButton)GetChildAt(4);
        }
    }
}