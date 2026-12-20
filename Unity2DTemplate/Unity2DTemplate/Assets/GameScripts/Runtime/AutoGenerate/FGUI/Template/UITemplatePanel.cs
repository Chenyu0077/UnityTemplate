/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Template
{
    public partial class UITemplatePanel : GComponent
    {
        public Controller m_mode;
        public GGraph m_panelBg;
        public GTextField m_titleTxt;
        public GTextField m_subtitleTxt;
        public GGraph m_headerDivider;
        public GList m_itemList;
        public GTextField m_emptyTxt;
        public GTextField m_countTxt;
        public UITemplateButton m_closeBtn;
        public UITemplateButton m_cancelBtn;
        public UITemplateButton m_confirmBtn;
        public const string URL = "ui://tmpl2611r00003";

        public static UITemplatePanel CreateInstance()
        {
            return (UITemplatePanel)UIPackage.CreateObject("Template", "TemplatePanel");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_mode = GetControllerAt(0);
            m_panelBg = (GGraph)GetChildAt(0);
            m_titleTxt = (GTextField)GetChildAt(1);
            m_subtitleTxt = (GTextField)GetChildAt(2);
            m_headerDivider = (GGraph)GetChildAt(3);
            m_itemList = (GList)GetChildAt(4);
            m_emptyTxt = (GTextField)GetChildAt(5);
            m_countTxt = (GTextField)GetChildAt(6);
            m_closeBtn = (UITemplateButton)GetChildAt(7);
            m_cancelBtn = (UITemplateButton)GetChildAt(8);
            m_confirmBtn = (UITemplateButton)GetChildAt(9);
        }
    }
}