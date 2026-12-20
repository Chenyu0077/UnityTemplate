using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.IO;

namespace GameScripts.Editor
{
    public class EditorTools
    {
        // ── 打包后清理调试产物 ───────────────────────────────────────────────

        [UnityEditor.Callbacks.PostProcessBuild(100)]
        public static void CleanBuildDebugArtifacts(BuildTarget _, string buildPath)
        {
            string buildDir = Path.GetDirectoryName(buildPath);

            // 递归查找并删除所有 il2cppOutput 目录
            string[] outputFiles = Directory.GetDirectories(buildDir, "il2cppOutput", SearchOption.AllDirectories);
            foreach (string il2cppOutputDir in outputFiles)
            {
                Directory.Delete(il2cppOutputDir, true);
                Debug.Log($"[EditorTools] 已删除 il2cppOutput：{il2cppOutputDir}");
            }

            // 删除所有 .pdb 调试符号文件（GameAssembly.pdb 约 624MB）
            string[] pdbFiles = Directory.GetFiles(buildDir, "*.pdb", SearchOption.AllDirectories);
            foreach (string pdb in pdbFiles)
            {
                File.Delete(pdb);
                Debug.Log($"[EditorTools] 已删除 pdb：{pdb}");
            }

            Debug.Log("[EditorTools] 打包后清理完成。");
        }
    }
}
