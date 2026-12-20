/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;
using FairyGUI.Utils;

namespace GameScripts.Generate.FGUI.Mod
{
    public partial class UIModDescriptionPanel : GComponent
    {
        public GTextField m_descriptionTxt;
        public const string URL = "ui://modv2611r00009";

        public static UIModDescriptionPanel CreateInstance()
        {
            return (UIModDescriptionPanel)UIPackage.CreateObject("Mod", "ModDescriptionPanel");
        }

        public override void ConstructFromXML(XML xml)
        {
            base.ConstructFromXML(xml);

            m_descriptionTxt = (GTextField)GetChildAt(0);
        }
    }
}