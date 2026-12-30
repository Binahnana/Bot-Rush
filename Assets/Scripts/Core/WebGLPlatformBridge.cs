using System.Runtime.InteropServices;
using UnityEngine;

namespace Phosphor94
{
    /// <summary>
    /// Cross-platform bridge isolating WebGL browser interop (clipboard, import prompt, IDBFS sync, frame pacing).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class WebGLPlatformBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern int BotRush_CopyText(string text);

        [DllImport("__Internal")]
        private static extern string BotRush_PromptImportText(string title);

        [DllImport("__Internal")]
        private static extern void BotRush_SyncFilesystem();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ConfigureWebGLRuntime()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
#endif
        }

        public static bool CopyToClipboard(string text)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return BotRush_CopyText(text ?? string.Empty) != 0;
#else
            GUIUtility.systemCopyBuffer = text ?? string.Empty;
            return true;
#endif
        }

        public static bool TryGetImportText(string promptTitle, out string text, out bool cancelled)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            string res = BotRush_PromptImportText(promptTitle ?? "请粘贴地图分享码 (Ctrl+V):");
            if (res == null)
            {
                cancelled = true;
                text = string.Empty;
                return false;
            }
            cancelled = false;
            text = res;
            return true;
#else
            cancelled = false;
            text = GUIUtility.systemCopyBuffer ?? string.Empty;
            return true;
#endif
        }

        public static void SyncPersistentStorage()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            BotRush_SyncFilesystem();
            PlayerPrefs.Save();
#endif
        }
    }
}
