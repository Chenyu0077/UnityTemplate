/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Mod
{
    public partial class UIModView : GComponent
    {
        public GGraph m_modalShield;
        public UIModLayout m_layout;
        public const string URL = "ui://modv2611r00012";

        public static UIModView CreateInstance()
        {
            return (UIModView)UIPackage.CreateObject("Mod", "ModView");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_modalShield = (GGraph)GetChildAt(0);
            m_layout = (UIModLayout)GetChildAt(1);
        }
    }
}