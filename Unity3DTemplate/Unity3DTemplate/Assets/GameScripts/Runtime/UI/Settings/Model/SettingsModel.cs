using UnityEngine;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    /// <summary>Preferences shared by the main menu and the running game.</summary>
    public sealed class SettingsModel : BaseModel
    {
        private const string Prefix = "GameCoop.Settings.";
        public static readonly int[] FrameRates = { 30, 60, 120, -1 };
        public float Volume { get; set; }
        public bool Fullscreen { get; set; }
        public int FrameRate { get; set; }

        public override void Initialize()
        {
            Load();
        }

        public override void OnRelease()
        {
            Volume = 1;
            Fullscreen = false;
            FrameRate = 60;
        }

        public void Load()
        {
            Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Volume", 1));
            Fullscreen = PlayerPrefs.GetInt(Prefix + "Fullscreen", Screen.fullScreen ? 1 : 0) != 0;
            FrameRate = PlayerPrefs.GetInt(Prefix + "FrameRate", 60);
            if (System.Array.IndexOf(FrameRates, FrameRate) < 0) FrameRate = 60;
        }

        public void Apply(bool save)
        {
            Volume = Mathf.Clamp01(Volume);
            AudioListener.volume = Volume;
            Screen.fullScreen = Fullscreen;
            // vSync takes precedence over targetFrameRate on desktop.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = FrameRate;
            if (!save) return;
            PlayerPrefs.SetFloat(Prefix + "Volume", Volume);
            PlayerPrefs.SetInt(Prefix + "Fullscreen", Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "FrameRate", FrameRate);
            PlayerPrefs.Save();
        }
    }
}
