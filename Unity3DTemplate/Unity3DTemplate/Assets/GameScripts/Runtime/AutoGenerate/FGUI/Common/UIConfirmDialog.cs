/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Common
{
    public partial class UIConfirmDialog : GComponent
    {
        public GGraph m_modalShield;
        public GGraph m_dialogBg;
        public GTextField m_titleTxt;
        public GTextField m_messageTxt;
        public UIMenuBtn m_confirmBtn;
        public UIMenuBtn m_cancelBtn;
        public const string URL = "ui://f70pfjtkr00007";

        public static UIConfirmDialog CreateInstance()
        {
            return (UIConfirmDialog)UIPackage.CreateObject("Common", "ConfirmDialog");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_modalShield = (GGraph)GetChildAt(0);
            m_dialogBg = (GGraph)GetChildAt(1);
            m_titleTxt = (GTextField)GetChildAt(2);
            m_messageTxt = (GTextField)GetChildAt(3);
            m_confirmBtn = (UIMenuBtn)GetChildAt(4);
            m_cancelBtn = (UIMenuBtn)GetChildAt(5);
        }
    }
}