/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Loading
{
    public partial class UILoadingLayout : GComponent
    {
        public GGraph m_backdrop;
        public GTextField m_titleTxt;
        public GGraph m_progressTrack;
        public GGraph m_progressFill;
        public GTextField m_percentTxt;
        public GTextField m_tipTxt;
        public const string URL = "ui://load2613r00001";

        public static UILoadingLayout CreateInstance()
        {
            return (UILoadingLayout)UIPackage.CreateObject("Loading", "LoadingLayout");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_backdrop = (GGraph)GetChildAt(0);
            m_titleTxt = (GTextField)GetChildAt(1);
            m_progressTrack = (GGraph)GetChildAt(2);
            m_progressFill = (GGraph)GetChildAt(3);
            m_percentTxt = (GTextField)GetChildAt(4);
            m_tipTxt = (GTextField)GetChildAt(5);
        }
    }
}