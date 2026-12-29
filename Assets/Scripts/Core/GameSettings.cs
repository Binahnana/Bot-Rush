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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnSettingsChanged = null;
        }

        public static bool CrtEffectEnabled
        {
            get => PlayerPrefs.GetInt(CrtFxKey, 1) != 0;
            set
            {
                bool current = CrtEffectEnabled;
                if (current == value) return;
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
                bool current = ScreenShakeEnabled;
                if (current == value) return;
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
                if (Mathf.Approximately(RetroAudioManager.MusicVolume, Mathf.Clamp01(value))) return;
                RetroAudioManager.MusicVolume = value;
                OnSettingsChanged?.Invoke();
            }
        }

        public static float SfxVolume
        {
            get => RetroAudioManager.SfxVolume;
            set
            {
                if (Mathf.Approximately(RetroAudioManager.SfxVolume, Mathf.Clamp01(value))) return;
                RetroAudioManager.SfxVolume = value;
                OnSettingsChanged?.Invoke();
            }
        }
    }
}
