//------------------------------
// ZEngine
// 作者: Chenyu
//------------------------------

using System.Collections.Generic;
using System.Reflection;
using GameScripts.Modules.Mod;
using UnityEngine;
using ZEngine.Manager.Log;

namespace GameScripts.Modules.Mod
{

/// <summary>
/// MOD运行上下文
/// 提供MOD运行时所需的信息
/// </summary>
public class ModContext
{
    /// <summary>
    /// MOD信息
    /// </summary>
    public ModInfo Info;

    /// <summary>
    /// Preview图标
    /// </summary>
    public Texture2D PreviewImage;

    /// <summary>
    /// 配置json数据
    /// </summary>
    public List<LanguageItem> LanguageItems;
    public List<FieldItem> FieldItems;
    public List<AssetItem> AssetItems;



    /// <summary>
    /// 是否开启MOD
    /// </summary>
    private bool _isActive = false;
    public bool IsActive
    {
        get { return _isActive; }
        set
        {
            if (_isActive == value)
                return;

            // 先执行生命周期调用；成功后再更新 _isActive，保证状态与方法调用一致：
            // OnLoad/OnUnload 失败时 _isActive 保持原值（不变成 true），避免" IsActive=true 但生命周期未真正执行"的矛盾
            if (value)
            {
                bool ok = InvokeOnLoad();
                if (ok)
                    _isActive = true;
                // 失败时 _isActive 仍为 false，Update 不会驱动 OnUpdate
            }
            else
            {
                InvokeOnUnload();
                // 卸载无论成功与否都标记为未激活，确保不再被 Update 驱动
                _isActive = false;
                // 释放该 MOD 的独立日志 writer（flush 后关闭文件句柄，重载场景不泄漏）
                ModLogService.CloseMod(Info?.id);
                // 清理该 MOD 注册的调试按钮（兜底未 Dispose 的注册，防陈旧回调残留）
                ModDebugApi.ClearModButtons(Info?.id);
            }
        }
    }

    /// <summary>
    /// 是否实现 IModEntry 接口（true 时走接口调用，false 时走 MethodInfo 反射）
    /// </summary>
    public bool IsModEntry { get; set; }

    /// <summary>
    /// 若实现 IModEntry，持有接口引用以便直接调用，避免反射开销
    /// </summary>
    public IModEntry ModEntry { get; set; }


    /// <summary>
    /// DLL主入口类实例
    /// </summary>
    public object ClassInstance { get; set; }

    public MethodInfo OnLoadMethod { get; set; }
    public MethodInfo OnUpdateMethod { get; set; }
    public MethodInfo OnUnloadMethod { get; set; }

    /// <summary>
    /// 每帧调用 OnUpdate（由 ModMgr.Update 驱动）
    /// </summary>
    public void InvokeOnUpdate()
    {
        // 纯资源/配置 MOD 无代码可驱动，直接返回（避免每帧无意义的归属推栈开销）
        if (ClassInstance == null && ModEntry == null)
            return;

        // 推栈当前 MOD id：回调内 ModLogApi 调用据此自动归属。
        // 保存/还原旧值（而非置 null）保证嵌套激活（如 OnLoad 内触发其他 MOD 生命周期）后归属不被冲掉
        var prevModId = ModLogService.CurrentModId.Value;
        ModLogService.CurrentModId.Value = Info?.id;
        try
        {
            if (IsModEntry)
            {
                if (ModEntry == null)
                    return;
                try { ModEntry.OnUpdate(); }
                catch (System.Exception e)
                {
                    LogLifecycleError("OnUpdate failed", e);
                    _isActive = false;
                }
                return;
            }
            MethodInvoke(OnUpdateMethod);
        }
        finally
        {
            ModLogService.CurrentModId.Value = prevModId;
        }
    }

    /// <returns>true=OnLoad 成功；false=失败或空方法</returns>
    private bool InvokeOnLoad()
    {
        // 纯资源/配置 MOD（无 DLL 代码）：无生命周期可调，视为成功，
        // 使 IsActive 可置 true——资源替换/本地化/字段补丁仍经 BuildAssetCache 生效
        if (ClassInstance == null && ModEntry == null)
            return true;

        var prevModId = ModLogService.CurrentModId.Value;
        ModLogService.CurrentModId.Value = Info?.id;
        try
        {
            if (IsModEntry)
            {
                if (ModEntry == null)
                    return false;
                try { ModEntry.OnLoad(); return true; }
                catch (System.Exception e)
                {
                    LogLifecycleError("OnLoad failed", e);
                    return false;
                }
            }
            // 反射路径下入口类未提供 OnLoad（纯依赖库/只实现部分生命周期的方法）：
            // 无可调方法视为成功，与 TryLoadModCode 的"lifecycle calls will be skipped"警告一致，
            // 否则该 MOD 注册后点「启用」会因 InvokeOnLoad 返回 false 永远静默失败
            if (OnLoadMethod == null)
                return true;
            return MethodInvoke(OnLoadMethod);
        }
        finally
        {
            ModLogService.CurrentModId.Value = prevModId;
        }
    }

    private void InvokeOnUnload()
    {
        var prevModId = ModLogService.CurrentModId.Value;
        ModLogService.CurrentModId.Value = Info?.id;
        try
        {
            if (IsModEntry)
            {
                if (ModEntry == null)
                    return;
                try { ModEntry.OnUnload(); }
                catch (System.Exception e)
                {
                    LogLifecycleError("OnUnload failed", e);
                }
                return;
            }
            MethodInvoke(OnUnloadMethod);
        }
        finally
        {
            ModLogService.CurrentModId.Value = prevModId;
        }
    }

    /// <returns>true=调用成功（含方法为 null 时返回 false，表示未真正执行）</returns>
    private bool MethodInvoke(MethodInfo method)
    {
        if(method == null || ClassInstance == null)
            return false;

        try
        {
            method.Invoke(ClassInstance, null);
            return true;
        }
        catch(System.Exception e)
        {
            // 反射调用异常被包在 TargetInvocationException 里，{e} 会带上内层完整信息与堆栈
            LogLifecycleError($"method [{method.Name}] invoke failed", e);
            return false;
        }
    }

    /// <summary>
    /// 生命周期异常统一记录：全局日志（完整异常含堆栈）+ 该 MOD 独立日志文件（立即落盘，崩溃前可见）
    /// </summary>
    private void LogLifecycleError(string what, System.Exception e)
    {
        string msg = $"{what}: {e}";
        LogManager.Instance.Error($"[Mod:{Info?.id}] {msg}");
        ModLogService.Write(Info?.id, ModLogLevel.Error, msg, immediate: true);
    }
}
}
