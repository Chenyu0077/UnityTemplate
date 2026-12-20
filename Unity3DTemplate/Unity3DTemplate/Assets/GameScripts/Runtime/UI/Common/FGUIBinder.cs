using GameScripts.Generate.FGUI.Common;
using GameScripts.Generate.FGUI.Loading;
using GameScripts.Generate.FGUI.MainMenu;
using GameScripts.Generate.FGUI.Mod;
using GameScripts.Generate.FGUI.Settings;
using GameScripts.Generate.FGUI.Template;

namespace GameScripts.UI
{
    /// <summary>
    /// 集中注册 FairyGUI 发布的组件类型。
    /// 必须在任何 <c>UIPackage.CreateObject</c> 之前调用一次。
    /// 重复调用是幂等的：FairyGUI 的注册表以 URL 为键，重复写入只覆盖同一个值。
    /// 新增 UI 包时，在此追加对应的 <c>XxxBinder.BindAll()</c>。
    /// </summary>
    public static class FGUIBinder
    {
        public static void BindAll()
        {
            CommonBinder.BindAll();
            LoadingBinder.BindAll();
            MainMenuBinder.BindAll();
            ModBinder.BindAll();
            SettingsBinder.BindAll();
            TemplateBinder.BindAll();
        }
    }
}
