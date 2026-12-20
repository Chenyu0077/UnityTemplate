using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GameScripts.UI
{
    [Serializable]
    public sealed class LocalModInfoModel
    {
        public string id;
        public string name;
        public string version;
        /// <summary>
        /// 清单中可选的作者名称，缺省时由界面显示未声明。
        /// </summary>
        public string author;
        public string description;
    }

    /// <summary>Reads metadata only. Loading executable MOD content requires a separate runtime.</summary>
    public static class LocalModCatalogModel
    {
        public static string DirectoryPath => Path.Combine(Application.persistentDataPath, "Mods");

        public static List<LocalModInfoModel> Read(string directory, out string error)
        {
            var result = new List<LocalModInfoModel>();
            error = string.Empty;
            if (!Directory.Exists(directory)) return result;
            try
            {
                foreach (string folder in Directory.GetDirectories(directory))
                {
                    string manifest = Path.Combine(folder, "info.json");
                    if (!File.Exists(manifest)) manifest = Path.Combine(folder, "mod.json");
                    if (!File.Exists(manifest)) continue;
                    try
                    {
                        // Avoid accidentally reading an enormous or non-manifest file.
                        if (new FileInfo(manifest).Length > 65536) throw new InvalidDataException("MOD 清单超过 64 KB");
                        var mod = JsonUtility.FromJson<LocalModInfoModel>(File.ReadAllText(manifest));
                        if (mod == null || string.IsNullOrWhiteSpace(mod.id) || string.IsNullOrWhiteSpace(mod.name))
                            throw new InvalidDataException("缺少 id 或 name");
                        result.Add(mod);
                    }
                    catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException)
                    {
                        error += Path.GetFileName(folder) + "：" + ex.Message + "\n";
                    }
                }
                result.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                error += ex.Message;
            }
            return result;
        }
    }
}
