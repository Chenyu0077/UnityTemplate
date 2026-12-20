using UnityEditor;

namespace GameScripts.Editor
{
    /// <summary>
    /// 修正 Unity 生成的 .csproj 里的 XML 编码声明。
    ///
    /// Unity 2022.3 用 StringWriter（.NET 里是 UTF-16）拼 XML，于是声明写成
    /// <c>&lt;?xml version="1.0" encoding="utf-16"?&gt;</c>，但落盘时用的是 UTF-8（带 BOM）。
    /// MSBuild 命令行能容忍这个不一致，Roslyn 语言服务器（VS Code 的 C# / C# Dev Kit）
    /// 却会直接抛：
    /// <code>
    /// 未能加载项目文件。There is no Unicode byte order mark. Cannot switch to Unicode.
    /// </code>
    /// 工程加载失败后没有任何引用，编辑器就会把整个工程的 System.* 报成
    /// CS0518「预定义类型 System.Object 未定义或导入」。
    ///
    /// 这里把声明改成 utf-8，与实际落盘编码一致；Unity 每次重新生成工程文件都会经过这里。
    /// </summary>
    public sealed class GeneratedCsprojEncodingFix : AssetPostprocessor
    {
        private const string Utf16Declaration = "encoding=\"utf-16\"";
        private const string Utf8Declaration = "encoding=\"utf-8\"";

        public static string OnGeneratedCSProject(string path, string content)
        {
            return content?.Replace(Utf16Declaration, Utf8Declaration) ?? content;
        }
    }
}
