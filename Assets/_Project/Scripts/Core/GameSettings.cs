using UnityEngine;

namespace LastOrders.Core
{
    /// <summary>
    /// Player options (volume, fullscreen) saved in PlayerPrefs and re-applied when the game starts.
    /// </summary>
    public static class GameSettings
    {
        const string MasterVolumeKey = "settings.masterVolume";
        const string FullscreenKey = "settings.fullscreen";
        const float DefaultMasterVolume = 0.8f;

        /// <summary>Overall game volume from 0 (muted) to 1 (full).</summary>
        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(MasterVolumeKey, DefaultMasterVolume);
            set
            {
                float volume = Mathf.Clamp01(value);
                AudioListener.volume = volume;
                PlayerPrefs.SetFloat(MasterVolumeKey, volume);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Whether the game runs fullscreen. Defaults to the current window mode.</summary>
        public static bool Fullscreen
        {
            get => PlayerPrefs.HasKey(FullscreenKey) ? PlayerPrefs.GetInt(FullscreenKey) == 1 : Screen.fullScreen;
            set
            {
                Screen.fullScreen = value;
                PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplySavedSettings()
        {
            AudioListener.volume = MasterVolume;
            if (PlayerPrefs.HasKey(FullscreenKey)) Screen.fullScreen = Fullscreen;
        }
    }
}
