using System;
using UnityEngine;

namespace Phosphor94
{
    /// <summary>
    /// Persistent runtime display, camera, and audio preferences for Bot Rush.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GameSettings
    {
        private const string CrtFxKey = "BotRush_CrtFx";
        private const string ScreenShakeKey = "BotRush_ScreenShake";

        public static event Action OnSettingsChanged;

        public static bool CrtEffectEnabled
        {
            get => PlayerPrefs.GetInt(CrtFxKey, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(CrtFxKey, value ? 1 : 0);
                PlayerPrefs.Save();
                OnSettingsChanged?.Invoke();
            }
        }

        public static bool ScreenShakeEnabled
        {
            get => PlayerPrefs.GetInt(ScreenShakeKey, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(ScreenShakeKey, value ? 1 : 0);
                PlayerPrefs.Save();
                OnSettingsChanged?.Invoke();
            }
        }

        public static float MusicVolume
        {
            get => RetroAudioManager.MusicVolume;
            set
            {
                RetroAudioManager.MusicVolume = value;
                PlayerPrefs.Save();
                OnSettingsChanged?.Invoke();
            }
        }

        public static float SfxVolume
        {
            get => RetroAudioManager.SfxVolume;
            set
            {
                RetroAudioManager.SfxVolume = value;
                PlayerPrefs.Save();
                OnSettingsChanged?.Invoke();
            }
        }
    }
}
