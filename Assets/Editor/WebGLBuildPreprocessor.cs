using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Phosphor94.Editor
{
    /// <summary>
    /// Ensures official_sectors.json is mirrored into Assets/Resources/Levels before builds
    /// so platforms without synchronous StreamingAssets file I/O (such as WebGL) can load it synchronously.
    /// </summary>
    public class WebGLBuildPreprocessor : IPreprocessBuildWithReport
    {
        private const string SourcePath = "Assets/StreamingAssets/Levels/official_sectors.json";
        private const string TargetPath = "Assets/Resources/Levels/official_sectors.json";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            SyncOfficialSectorsToResources();
        }

        [MenuItem("Tools/Bot Rush/Sync Official Sectors to Resources")]
        public static void SyncOfficialSectorsToResources()
        {
            if (!File.Exists(SourcePath))
            {
                Debug.LogWarning($"[WebGLBuildPreprocessor] Source file not found: '{SourcePath}'. Skipping sync.");
                return;
            }

            byte[] srcBytes = File.ReadAllBytes(SourcePath);
            string targetDir = Path.GetDirectoryName(TargetPath);
            if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            bool needsCopy = true;
            if (File.Exists(TargetPath))
            {
                byte[] dstBytes = File.ReadAllBytes(TargetPath);
                if (BytesEqual(srcBytes, dstBytes))
                {
                    needsCopy = false;
                }
            }

            if (needsCopy)
            {
                File.WriteAllBytes(TargetPath, srcBytes);
                AssetDatabase.ImportAsset(TargetPath, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log($"[WebGLBuildPreprocessor] Synced '{SourcePath}' -> '{TargetPath}' ({srcBytes.Length} bytes).");
            }
            else
            {
                Debug.Log($"[WebGLBuildPreprocessor] '{TargetPath}' is already up to date ({srcBytes.Length} bytes).");
            }
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }
    }
}
