
namespace GameScripts.Core
{
    /// <summary>
    /// YooAsset 资源路径约定。新增资源目录时在这里集中声明，避免散落字符串。
    /// <para>路径是相对 <c>GameAssetPaths.AssetRoot</c> 的 location，不带扩展名。</para>
    /// </summary>
    public static class AssetPaths
    {
        // 音频
        public const string MusicPath = "Audio/Music/";
        public const string VoicePath = "Audio/Voices/";
        // 构建内的 AudioMixer 资产。YooAsset location 不带 .mixer 扩展名。
        public const string GameAudioMixerPath = "Audio/Mixers/GameAudio";

        // 场景
        public const string ScenePath = "Scenes/";

        // 纹理 / 贴图
        public const string TexturePath = "Art/Shared/Textures/";
        public const string SpritePath = "UI/Icons/";

        // Prefab
        public const string PrefabPath = "Prefabs/";

        // 配置文件
        public const string ConfigPath = "Configs/";
        public const string Config_Json = "Configs/Json/";

        // Luban 导表数据目录（与 Assets/DataTables/gen.bat 的 outputDataDir 一致）
        public const string DefPath = "Configs/Json/";

        // 材质
        public const string MaterialPath = "Art/Shared/Materials/";

        // ScriptableObject
        public const string SOPath = "Configs/SO/";

        // UI（FairyGUI 包体）
        public const string FGUIPath = "UI/FGUI/";

        // 着色器
        public const string ShaderPath = "Art/Shared/Shaders/";

        // 动画
        public const string AnimationPath = "Animation/";

        // 字体
        public const string FontPath = "Art/Shared/Fonts/";
    }
}
