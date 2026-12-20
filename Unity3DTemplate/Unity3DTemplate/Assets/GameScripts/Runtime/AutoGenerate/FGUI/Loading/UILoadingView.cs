/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Loading
{
    public partial class UILoadingView : GComponent
    {
        public UILoadingLayout m_layout;
        public const string URL = "ui://load2613r00002";

        public static UILoadingView CreateInstance()
        {
            return (UILoadingView)UIPackage.CreateObject("Loading", "LoadingView");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_layout = (UILoadingLayout)GetChildAt(0);
        }
    }
}