using Cysharp.Threading.Tasks;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Networking;
using ZEngine.Manager.Localization;
using ZEngine.Manager.Log;

namespace GameScripts.Modules.Mod
{

/// <summary>
/// MOD执行器
/// </summary>
public class ModExcuter
{
    private static readonly PatchRuleService ruleService = new PatchRuleService();

    /// <summary>
    /// 获取资源(Image、Audio)
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="item"></param>
    /// <returns></returns>
    public static async UniTask<T> GetAsset<T>(string rootPath, AssetItem item) where T : UnityEngine.Object 
    {
        var assetType = ConvertToAssetType(item.assetType);
        if (assetType == AssetType.Unknown)
        {
            LogManager.Instance.Warning($"[ModExcuter] Unknown asset type: {item.assetType}");
            return default;
        }

        string path = Path.Combine(rootPath, item.assetPath);

        UnityEngine.Object asset = null;
        if (assetType == AssetType.Image)
        {
            asset = LoadTexture2D(path);
        }
        else if(assetType == AssetType.Audio)
        {
            asset = await LoadAudioClip(path);
        }

        return asset as T;
    }


    /// <summary>
    /// 获取本地化文本
    /// </summary>
    /// <param name="item"></param>
    /// <returns></returns>
    public static string GetLocalizationText(LanguageItem item)
    {
        if (item == null)
        {
            LogManager.Instance.Warning($"[ModExcuter] LanguageItem is null");
            return string.Empty;
        }
        return LocalizationManager.Instance.GetText($"{item.key}");
    }

    /// <summary>
    /// 仅用于修改已经加载的配置数据
    /// </summary>
    /// <param name="item"></param>
    public static void ModifyField(object target, FieldItem item)
    {
        if (target == null)
        {
            LogManager.Instance.Warning("[ModExcuter] Target is null");
            return;
        }

        if (item == null)
        {
            LogManager.Instance.Warning("[ModExcuter] FieldItem is null");
            return;
        }

        var type = target.GetType();

        var field = type.GetField(item.fieldName,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        if (field == null)
        {
            LogManager.Instance.Warning($"[ModExcuter] Field not found: {item.fieldName}");
            return;
        }

        var originValue = field.GetValue(target);

        if (originValue == null)
            return;

        ruleService.PatchField(originValue, field.FieldType, item);
        field.SetValue(target, originValue);
    }

    /// <summary>
    /// 修改静态字段（按 className 反射定位类型，无需目标实例）。
    /// 用于 MOD 的 field.json 中声明的静态配置字段，由 ModMgr.BuildAssetCache 统一应用。
    /// </summary>
    public static void ModifyStaticField(FieldItem item)
    {
        if (item == null)
        {
            LogManager.Instance.Warning("[ModExcuter] FieldItem is null");
            return;
        }

        var field = ResolveStaticField(item.className, item.fieldName);
        if (field == null)
        {
            LogManager.Instance.Warning($"[ModExcuter] Static field not found: {item.className}.{item.fieldName}");
            return;
        }

        var originValue = field.GetValue(null);
        if (originValue == null)
            return;

        ruleService.PatchField(originValue, field.FieldType, item);
        field.SetValue(null, originValue);
    }

    /// <summary>
    /// 在所有已加载程序集中按 "Namespace.ClassName" 定位类型与静态字段。
    /// 同时支持 entryClass 形式的全限定类名。
    /// </summary>
    private static System.Reflection.FieldInfo ResolveStaticField(string className, string fieldName)
    {
        if (string.IsNullOrEmpty(className) || string.IsNullOrEmpty(fieldName))
            return null;

        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type type = null;
            try
            {
                type = asm.GetType(className);
            }
            catch
            {
                // 部分程序集反射 GetType 可能抛异常，跳过
                continue;
            }

            if (type == null)
                continue;

            return type.GetField(fieldName,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        }

        // className 未在任何程序集中找到：提示 MOD 作者 className 必须是全限定名（含命名空间）
        LogManager.Instance.Warning($"[ModExcuter] ResolveStaticField: type [{className}] not found in any loaded assembly. " +
            $"Ensure className in field.json is the fully-qualified name (Namespace.ClassName) and the assembly is loaded before ApplyFieldPatches.");
        return null;
    }


    #region 内部
    private static AssetType ConvertToAssetType(string type)
    {
        if (Enum.TryParse(type, out AssetType result))
        {
            return result;
        }
        LogManager.Instance.Warning($"[ModExcuter] Invalid asset type: {type}");
        return AssetType.Unknown;
    }

    private static Texture2D LoadTexture2D(string path)
    {
        if(!File.Exists(path))
        {
            LogManager.Instance.Warning($"[ModExcuter] File not found: {path}");
            return null;
        }

        byte[] bytes = File.ReadAllBytes(path);
        Texture2D texture = new Texture2D(256, 256, TextureFormat.RGBA32, false);
        texture.LoadImage(bytes);

        return texture;
    }

    private static async UniTask<AudioClip> LoadAudioClip(string path)
    {
        if (!File.Exists(path))
        {
            LogManager.Instance.Warning($"[ModExcuter] File not found: {path}");
            return null;
        }

        using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(path, AudioType.MPEG))
        {
            await request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
                return null;

            return DownloadHandlerAudioClip.GetContent(request);
        }           
    }
    #endregion
}
}
