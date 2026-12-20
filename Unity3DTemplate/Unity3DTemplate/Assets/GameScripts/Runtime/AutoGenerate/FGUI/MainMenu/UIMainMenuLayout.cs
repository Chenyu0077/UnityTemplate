/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.MainMenu
{
    public partial class UIMainMenuLayout : GComponent
    {
        public Controller m_sessionState;
        public GImage m_sceneBgPlaceholder;
        public GGraph m_menuBg;
        public GTextField m_genreTxt;
        public GTextField m_gameTitleTxt;
        public GTextField m_subtitleTxt;
        public GButton m_continueBtn;
        public GButton m_startBtn;
        public GButton m_settingsBtn;
        public GButton m_modsBtn;
        public GButton m_quitBtn;
        public GTextField m_statusTxt;
        public GTextField m_scenePlaceholderHintTxt;
        public const string URL = "ui://mnus2611r00006";

        public static UIMainMenuLayout CreateInstance()
        {
            return (UIMainMenuLayout)UIPackage.CreateObject("MainMenu", "MainMenuLayout");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_sessionState = GetControllerAt(0);
            m_sceneBgPlaceholder = (GImage)GetChildAt(0);
            m_menuBg = (GGraph)GetChildAt(1);
            m_genreTxt = (GTextField)GetChildAt(2);
            m_gameTitleTxt = (GTextField)GetChildAt(3);
            m_subtitleTxt = (GTextField)GetChildAt(4);
            m_continueBtn = (GButton)GetChildAt(5);
            m_startBtn = (GButton)GetChildAt(6);
            m_settingsBtn = (GButton)GetChildAt(7);
            m_modsBtn = (GButton)GetChildAt(8);
            m_quitBtn = (GButton)GetChildAt(9);
            m_statusTxt = (GTextField)GetChildAt(10);
            m_scenePlaceholderHintTxt = (GTextField)GetChildAt(11);
        }
    }
}