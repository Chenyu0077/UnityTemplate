//------------------------------
// ZEngine
// 作者: Chenyu
//-----------------------------

namespace GameScripts.Modules.Mod
{

/// <summary>
/// 所有拥有Assembly的MOD必须实现的程序入口
/// </summary>
public interface IModEntry
{
    /// <summary>
    /// 加载时调用，所有的初始化逻辑都应该放在这里
    /// </summary>
    void OnLoad();
    /// <summary>
    /// 每帧调用，所有的更新逻辑都应该放在这里
    /// </summary>
    void OnUpdate();
    /// <summary>
    /// 卸载时调用，所有的清理逻辑都应该放在这里
    /// </summary>
    void OnUnload();
}
}
