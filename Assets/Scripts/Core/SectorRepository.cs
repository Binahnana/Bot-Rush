using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Phosphor94
{
    [Serializable]
    public class SectorData
    {
        public string CodeName;
        public string DisplayTitle;
        public string ArchetypeTag;
        public SectorTheme Theme;
        public string[] Rows;

        public SectorData()
        {
        }

        public SectorData(SectorDefinition def)
        {
            CodeName = def.CodeName ?? "SECTOR";
            DisplayTitle = def.DisplayTitle ?? CodeName;
            ArchetypeTag = def.ArchetypeTag ?? "CUSTOM";
            Theme = def.Theme;
            Rows = SectorRepository.CloneRows(def.Rows);
        }

        public SectorDefinition ToDefinition()
        {
            return new SectorDefinition(
                CodeName ?? "SECTOR",
                DisplayTitle ?? (CodeName ?? "SECTOR"),
                ArchetypeTag ?? "CUSTOM",
                Theme,
                SectorRepository.CloneRows(Rows));
        }
    }

    [Serializable]
    public class SectorLibraryData
    {
        public int Version = 1;
        public List<SectorData> Sectors = new List<SectorData>();
    }

    /// <summary>
    /// JSON-backed repository for the 8 official sectors, with import/export helpers
    /// reserved for future custom player maps.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SectorRepository
    {
        private const int CurrentSchemaVersion = 1;

        private static bool _loaded;
        private static readonly List<SectorDefinition> _defaults = new List<SectorDefinition>();
        private static readonly List<SectorDefinition> _sectors = new List<SectorDefinition>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _loaded = false;
            _defaults.Clear();
            _sectors.Clear();
        }

        public static void ReloadFromDisk()
        {
            _loaded = false;
            if (_defaults.Count > 0)
            {
                EnsureLoaded(_defaults.ToArray());
            }
            else
            {
                _sectors.Clear();
            }
        }

        public static string EditorOfficialFilePath =>
            Path.Combine(Application.dataPath, "StreamingAssets", "Levels", "official_sectors.json");

        public static string StreamingOfficialFilePath =>
            Path.Combine(Application.streamingAssetsPath, "Levels", "official_sectors.json");

        public static string RuntimeOverrideFilePath =>
            Path.Combine(Application.persistentDataPath, "Levels", "official_sectors.json");

        public static string ActiveWritePath
        {
            get
            {
#if UNITY_EDITOR
                return EditorOfficialFilePath;
#else
                return RuntimeOverrideFilePath;
#endif
            }
        }

        public static int SectorCount => _sectors.Count;

        public static void RegisterDefaults(SectorDefinition[] defaults)
        {
            if (defaults == null || defaults.Length == 0) return;
            _defaults.Clear();
            for (int i = 0; i < defaults.Length; i++)
            {
                _defaults.Add(CloneDefinition(defaults[i]));
            }
        }

        public static void EnsureLoaded(SectorDefinition[] defaults)
        {
            if (_defaults.Count == 0 || (defaults != null && defaults.Length != _defaults.Count))
            {
                RegisterDefaults(defaults);
            }

            if (_loaded && _sectors.Count > 0)
                return;

            _sectors.Clear();
            bool loadedFromDisk = false;

#if UNITY_EDITOR
            string officialPath = EditorOfficialFilePath;
            if (TryLoadLibraryFromFile(officialPath, out List<SectorDefinition> diskSectors))
            {
                _sectors.AddRange(diskSectors);
                loadedFromDisk = true;
            }
#else
            if (TryLoadLibraryFromFile(RuntimeOverrideFilePath, out List<SectorDefinition> overrideSectors))
            {
                _sectors.AddRange(overrideSectors);
                loadedFromDisk = true;
            }
#if !UNITY_WEBGL
            else if (TryLoadLibraryFromFile(StreamingOfficialFilePath, out List<SectorDefinition> streamingSectors))
            {
                _sectors.AddRange(streamingSectors);
                loadedFromDisk = true;
            }
#endif
            if (!loadedFromDisk)
            {
                TextAsset bundled = Resources.Load<TextAsset>("Levels/official_sectors");
                if (bundled != null)
                {
                    if (TryLoadLibraryFromJson(bundled.text, "Resources/Levels/official_sectors", out List<SectorDefinition> bundledSectors))
                    {
                        _sectors.AddRange(bundledSectors);
                        loadedFromDisk = true;
                    }
                    Resources.UnloadAsset(bundled);
                }
            }
#endif

            if (!loadedFromDisk)
            {
                for (int i = 0; i < _defaults.Count; i++)
                {
                    _sectors.Add(CloneDefinition(_defaults[i]));
                }
            }

            _loaded = true;

#if UNITY_EDITOR
            if (!loadedFromDisk && _sectors.Count > 0 && !File.Exists(EditorOfficialFilePath))
            {
                SaveAll(out _);
            }
#endif
        }

        public static SectorDefinition GetSector(int index)
        {
            if (_sectors.Count == 0)
            {
                return new SectorDefinition("01_EMPTY", "SECTOR 01 // EMPTY", "EMPTY", SectorTheme.PhosphorGreen, CreateFallbackRows());
            }

            int clamped = Mathf.Clamp(index, 0, _sectors.Count - 1);
            return CloneDefinition(_sectors[clamped]);
        }

        public static SectorDefinition GetDefaultSector(int index)
        {
            if (_defaults.Count == 0)
                return GetSector(index);

            int clamped = Mathf.Clamp(index, 0, _defaults.Count - 1);
            return CloneDefinition(_defaults[clamped]);
        }

        public static void SetSector(int index, SectorDefinition def)
        {
            if (_sectors.Count == 0 || index < 0 || index >= _sectors.Count) return;
            _sectors[index] = CloneDefinition(def);
        }

        public static SectorDefinition ResetSectorToDefault(int index)
        {
            if (_sectors.Count == 0)
                return GetDefaultSector(index);

            int clamped = Mathf.Clamp(index, 0, _sectors.Count - 1);
            SectorDefinition def = GetDefaultSector(clamped);
            _sectors[clamped] = CloneDefinition(def);
            return CloneDefinition(def);
        }

        public static bool SaveAll(out string savedPath)
        {
            savedPath = ActiveWritePath;
            if (_sectors.Count == 0)
            {
                Debug.LogError($"[SectorRepository] Refusing to save empty sector list to '{savedPath}'.");
                return false;
            }

            string tempPath = savedPath + ".tmp";
            try
            {
                string dir = Path.GetDirectoryName(savedPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                SectorLibraryData lib = new SectorLibraryData
                {
                    Version = CurrentSchemaVersion,
                    Sectors = new List<SectorData>(_sectors.Count)
                };

                for (int i = 0; i < _sectors.Count; i++)
                {
                    lib.Sectors.Add(new SectorData(_sectors[i]));
                }

                string json = JsonUtility.ToJson(lib, true);
#if UNITY_WEBGL && !UNITY_EDITOR
                File.WriteAllText(savedPath, json);
                WebGLPlatformBridge.SyncPersistentStorage();
#else
                File.WriteAllText(tempPath, json);

                if (File.Exists(savedPath))
                {
                    File.Replace(tempPath, savedPath, null);
                }
                else
                {
                    File.Move(tempPath, savedPath);
                }
#endif
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SectorRepository] Failed to save '{savedPath}': {ex.Message}");
                try
                {
                    if (File.Exists(tempPath))
                        File.Delete(tempPath);
                }
                catch
                {
                    // Ignore temp cleanup failures
                }
                return false;
            }
        }

        public static string ExportSectorJson(SectorDefinition def)
        {
            SectorData data = new SectorData(def);
            return JsonUtility.ToJson(data, true);
        }

        public static bool TryImportSectorJson(string json, out SectorDefinition def)
        {
            def = default;
            if (string.IsNullOrWhiteSpace(json))
                return false;

            try
            {
                SectorData data = JsonUtility.FromJson<SectorData>(json);
                if (data == null || data.Rows == null || data.Rows.Length == 0)
                    return false;

                def = NormalizeDefinition(data.ToDefinition());
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SectorRepository] Failed to import sector JSON: {ex.Message}");
                return false;
            }
        }

        public static string[] CloneRows(string[] rows)
        {
            if (rows == null || rows.Length == 0)
                return CreateFallbackRows();

            string[] copy = new string[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                copy[i] = rows[i] ?? string.Empty;
            }
            return copy;
        }

        private static bool TryLoadLibraryFromFile(string path, out List<SectorDefinition> result)
        {
            result = null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return false;

            try
            {
                string json = File.ReadAllText(path);
                return TryLoadLibraryFromJson(json, path, out result);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SectorRepository] Failed to read '{path}': {ex.Message}");
                return false;
            }
        }

        private static bool TryLoadLibraryFromJson(string json, string sourceLabel, out List<SectorDefinition> result)
        {
            result = null;
            if (string.IsNullOrWhiteSpace(json))
                return false;

            try
            {
                SectorLibraryData lib = JsonUtility.FromJson<SectorLibraryData>(json);
                if (lib == null || lib.Sectors == null || lib.Sectors.Count == 0)
                    return false;

                var list = new List<SectorDefinition>(lib.Sectors.Count);
                for (int i = 0; i < lib.Sectors.Count; i++)
                {
                    SectorData sd = lib.Sectors[i];
                    if (sd == null || sd.Rows == null || sd.Rows.Length < 4 || sd.Rows.Length > 256)
                    {
                        Debug.LogWarning($"[SectorRepository] Skipping invalid sector entry #{i} in '{sourceLabel}'.");
                        continue;
                    }

                    int maxWidth = 0;
                    for (int r = 0; r < sd.Rows.Length; r++)
                    {
                        int len = sd.Rows[r] != null ? sd.Rows[r].Length : 0;
                        if (len > maxWidth) maxWidth = len;
                    }
                    if (maxWidth < 4 || maxWidth > 512)
                    {
                        Debug.LogWarning($"[SectorRepository] Skipping sector entry #{i} with invalid width ({maxWidth}) in '{sourceLabel}'.");
                        continue;
                    }

                    list.Add(NormalizeDefinition(sd.ToDefinition()));
                }

                if (list.Count == 0)
                    return false;

                result = list;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SectorRepository] Failed to parse '{sourceLabel}': {ex.Message}");
                return false;
            }
        }

        private static SectorDefinition CloneDefinition(SectorDefinition def)
        {
            return NormalizeDefinition(new SectorDefinition(
                def.CodeName,
                def.DisplayTitle,
                def.ArchetypeTag,
                def.Theme,
                CloneRows(def.Rows)));
        }

        private static SectorDefinition NormalizeDefinition(SectorDefinition def)
        {
            string[] src = def.Rows;
            if (src == null || src.Length == 0)
            {
                src = CreateFallbackRows();
            }

            int maxWidth = 1;
            for (int r = 0; r < src.Length; r++)
            {
                int len = src[r] != null ? src[r].Length : 0;
                if (len > maxWidth) maxWidth = len;
            }

            string[] normalized = new string[src.Length];
            for (int r = 0; r < src.Length; r++)
            {
                string row = src[r] ?? string.Empty;
                if (row.Length < maxWidth)
                    row = row.PadRight(maxWidth, '.');
                normalized[r] = row;
            }

            def.CodeName = string.IsNullOrEmpty(def.CodeName) ? "SECTOR" : def.CodeName;
            def.DisplayTitle = string.IsNullOrEmpty(def.DisplayTitle) ? def.CodeName : def.DisplayTitle;
            def.ArchetypeTag = string.IsNullOrEmpty(def.ArchetypeTag) ? "CUSTOM" : def.ArchetypeTag;
            def.Rows = normalized;
            return def;
        }

        private static string[] CreateFallbackRows()
        {
            return new[]
            {
                "########################",
                "#......................#",
                "#..S................E..#",
                "########################"
            };
        }
    }
}
