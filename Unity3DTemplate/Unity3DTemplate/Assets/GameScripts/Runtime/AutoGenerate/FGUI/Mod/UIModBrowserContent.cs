/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Mod
{
    public partial class UIModBrowserContent : GComponent
    {
        public GTextField m_modCountTxt;
        public GGraph m_listBg;
        public GList m_modList;
        public GTextField m_emptyStateTxt;
        public GGraph m_detailBg;
        public GTextField m_modNameTxt;
        public GTextField m_modVersionTxt;
        public GTextField m_modAuthorTxt;
        public UIModDescriptionPanel m_descriptionPanel;
        public GTextField m_noticeTxt;
        public GButton m_refreshBtn;
        public GButton m_openFolderBtn;
        public const string URL = "ui://modv2611r00010";

        public static UIModBrowserContent CreateInstance()
        {
            return (UIModBrowserContent)UIPackage.CreateObject("Mod", "ModBrowserContent");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_modCountTxt = (GTextField)GetChildAt(0);
            m_listBg = (GGraph)GetChildAt(1);
            m_modList = (GList)GetChildAt(2);
            m_emptyStateTxt = (GTextField)GetChildAt(3);
            m_detailBg = (GGraph)GetChildAt(4);
            m_modNameTxt = (GTextField)GetChildAt(5);
            m_modVersionTxt = (GTextField)GetChildAt(6);
            m_modAuthorTxt = (GTextField)GetChildAt(7);
            m_descriptionPanel = (UIModDescriptionPanel)GetChildAt(8);
            m_noticeTxt = (GTextField)GetChildAt(9);
            m_refreshBtn = (GButton)GetChildAt(10);
            m_openFolderBtn = (GButton)GetChildAt(11);
        }
    }
}