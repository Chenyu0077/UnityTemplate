/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.MainMenu
{
    public partial class UIMainMenuView : GComponent
    {
        public UIMainMenuLayout m_layout;
        public GComponent m_confirmDialog;
        public const string URL = "ui://mnus2611r00008";

        public static UIMainMenuView CreateInstance()
        {
            return (UIMainMenuView)UIPackage.CreateObject("MainMenu", "MainMenuView");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_layout = (UIMainMenuLayout)GetChildAt(0);
            m_confirmDialog = (GComponent)GetChildAt(1);
        }
    }
}