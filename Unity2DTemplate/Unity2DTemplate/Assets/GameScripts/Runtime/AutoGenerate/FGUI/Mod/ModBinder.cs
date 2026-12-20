/** This is an automatically generated class by FairyGUI. Please do not modify it. **/

using FairyGUI;

namespace GameScripts.Generate.FGUI.Mod
{
    public class ModBinder
    {
        public static void BindAll()
        {
            UIObjectFactory.SetPackageItemExtension(UIModListItem.URL, typeof(UIModListItem));
            UIObjectFactory.SetPackageItemExtension(UIModDescriptionPanel.URL, typeof(UIModDescriptionPanel));
            UIObjectFactory.SetPackageItemExtension(UIModBrowserContent.URL, typeof(UIModBrowserContent));
            UIObjectFactory.SetPackageItemExtension(UIModLayout.URL, typeof(UIModLayout));
            UIObjectFactory.SetPackageItemExtension(UIModView.URL, typeof(UIModView));
        }
    }
}