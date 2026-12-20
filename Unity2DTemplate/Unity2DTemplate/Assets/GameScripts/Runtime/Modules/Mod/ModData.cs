//------------------------------
// ZEngine
// 作者: Chenyu
//------------------------------

using System.Collections.Generic;

namespace GameScripts.Modules.Mod
{

/// <summary>
/// MOD的信息（与MOD文件中的info.json相对应）
/// </summary>
public class ModInfo
{
    /// <summary>
    /// MOD唯一ID(publishedFileId)
    /// </summary>
    public string id;
    /// <summary>
    /// MOD名称
    /// </summary>
    public string name;
    /// <summary>
    /// 作者
    /// </summary>
    public string author;
    /// <summary>
    /// 版本号
    /// </summary>
    public string version;
    /// <summary>
    /// Steam上传时的标签
    /// </summary>
    public List<string> tags;
    /// <summary>
    /// 描述
    /// </summary>
    public string description;
    /// <summary>
    /// 是否是本地MOD
    /// </summary>
    public bool local;
    /// <summary>
    /// 程序集的主入口类，格式为 "Namespace.ClassName"
    /// </summary>
    public string entryClass;
    /// <summary>
    /// MOD依赖的其他MOD ID列表，加载时会确保这些MOD先被加载
    /// </summary>
    public List<string> dependencies = new List<string>();
}



public class LanguageItem
{
    public string key;   // 本地化文本的key，格式为 "Namespace.ClassName.FieldName" 
    public string zh;
    public string en;
}

public class FieldItem
{
    public string className;    // 类名
    public string fieldName;    // 字段名
    public List<PatchItem> patchItems;   // 字段修改项列表
}

public class PatchItem
{
    public string op;           // 操作类型
    public string value;        // 操作值
}

public class AssetItem
{
    public string assetType;    // 资源类型，可以是 "Image", "Audio" 等
    public string assetName;    // 资源名
    public string assetPath;    // 资源路径
}

public enum AssetType
{
    Unknown,
    Image,
    Audio
}
}
