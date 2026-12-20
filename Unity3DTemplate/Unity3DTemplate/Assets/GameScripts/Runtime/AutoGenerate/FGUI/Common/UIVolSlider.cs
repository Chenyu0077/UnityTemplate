/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Common
{
    public partial class UIVolSlider : GSlider
    {
        public GGraph m_trackBg;
        public const string URL = "ui://f70pfjtkr00003";

        public static UIVolSlider CreateInstance()
        {
            return (UIVolSlider)UIPackage.CreateObject("Common", "VolSlider");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_trackBg = (GGraph)GetChildAt(0);
        }
    }
}