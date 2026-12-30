using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Phosphor94
{
    [Serializable]
    public class CustomMapEntry
    {
        public string Id;
        public string Name;
        public SectorTheme Theme;
        public string[] Rows;

        public SectorDefinition ToSectorDefinition()
        {
            string safeName = CustomMapRepository.SanitizeName(Name, "自定义");
            return new SectorDefinition(
                safeName,
                $"自定义 // {safeName}",
                "自定义",
                Theme,
                CustomMapRepository.CloneRows(Rows));
        }
    }

    [Serializable]
    public class CustomMapLibraryData
    {
        public int Version = 1;
        public int NextMapNumber = 1;
        public List<CustomMapEntry> Maps = new List<CustomMapEntry>();
    }

    /// <summary>
    /// Isolated JSON repository for player-created custom maps stored under persistentDataPath.
    /// Completely separate from official sectors and allows saving an empty library (0 maps).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CustomMapRepository
    {
        public const int DefaultWidth = 48;
        public const int DefaultHeight = 16;
        public const int MinWidth = 24;
        public const int MaxWidth = 192;
        public const int MinHeight = 14;
        public const int MaxHeight = 56;
        public const int MaxNameLength = 12;

        private const int CurrentSchemaVersion = 1;
        private const string ValidTileChars = ".#-MVCBD^v<>ZzHhLRUNOIGXPQ*S@KE";
        private const string DefaultNamePrefix = "自定义_";
        private const string LegacyNamePrefix = "CUSTOM_";

        private static bool _loaded;
        private static int _nextMapNumber = 1;
        private static readonly List<CustomMapEntry> _maps = new List<CustomMapEntry>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _loaded = false;
            _nextMapNumber = 1;
            _maps.Clear();
        }

        public static string LibraryFilePath =>
            Path.Combine(Application.persistentDataPath, "CustomMaps", "custom_maps.json");

        public static int MapCount
        {
            get
            {
                EnsureLoaded();
                return _maps.Count;
            }
        }

        public static bool IsValidTileChar(char ch)
        {
            return ValidTileChars.IndexOf(ch) >= 0;
        }

        public static string SanitizeName(string raw, string fallback = "自定义")
        {
            string source = raw ?? string.Empty;
            char[] buffer = new char[MaxNameLength];
            int len = 0;

            for (int i = 0; i < source.Length && len < MaxNameLength; i++)
            {
                char ch = source[i];
                if (ch >= 'a' && ch <= 'z')
                    ch = (char)(ch - ('a' - 'A'));

                bool isCjk = (ch >= '\u4E00' && ch <= '\u9FFF');
                if (isCjk || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '_' || ch == '-')
                {
                    buffer[len++] = ch;
                }
            }

            if (len > 0)
                return new string(buffer, 0, len);

            if (!string.IsNullOrEmpty(fallback) && fallback != raw)
                return SanitizeName(fallback, "自定义");

            return "自定义";
        }

        public static SectorTheme SanitizeTheme(SectorTheme theme)
        {
            int val = (int)theme;
            if (val < 0 || val > 2)
                return SectorTheme.PhosphorGreen;
            return theme;
        }

        public static string[] SanitizeRows(string[] rows)
        {
            if (rows == null || rows.Length == 0)
                return CreateBlankRows(DefaultWidth, DefaultHeight);

            int maxWidth = 0;
            for (int r = 0; r < rows.Length; r++)
            {
                int rowLen = rows[r] != null ? rows[r].Length : 0;
                if (rowLen > maxWidth) maxWidth = rowLen;
            }

            int width = Mathf.Clamp(maxWidth > 0 ? maxWidth : DefaultWidth, MinWidth, MaxWidth);
            int height = Mathf.Clamp(rows.Length, MinHeight, MaxHeight);

            string[] sanitized = new string[height];
            char[] buf = new char[width];

            for (int r = 0; r < height; r++)
            {
                string src = (r < rows.Length && rows[r] != null) ? rows[r] : string.Empty;
                for (int c = 0; c < width; c++)
                {
                    char ch = c < src.Length ? src[c] : '.';
                    buf[c] = IsValidTileChar(ch) ? ch : '.';
                }
                sanitized[r] = new string(buf);
            }

            return sanitized;
        }

        public static void EnsureLoaded()
        {
            if (_loaded) return;

            _maps.Clear();
            _nextMapNumber = 1;

            string path = LibraryFilePath;
            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        CustomMapLibraryData lib = JsonUtility.FromJson<CustomMapLibraryData>(json);
                        if (lib != null)
                        {
                            _nextMapNumber = Mathf.Max(1, lib.NextMapNumber);
                            if (lib.Maps != null)
                            {
                                var seenIds = new HashSet<string>();
                                for (int i = 0; i < lib.Maps.Count; i++)
                                {
                                    CustomMapEntry raw = lib.Maps[i];
                                    if (raw == null) continue;

                                    string id = string.IsNullOrEmpty(raw.Id)
                                        ? GenerateId()
                                        : raw.Id;
                                    while (!seenIds.Add(id))
                                        id = GenerateId();

                                    string name = SanitizeName(raw.Name, $"{DefaultNamePrefix}{i + 1:00}");
                                    if (TryParseDefaultMapNumber(name, out int parsedNum) && parsedNum >= _nextMapNumber)
                                        _nextMapNumber = parsedNum + 1;

                                    _maps.Add(new CustomMapEntry
                                    {
                                        Id = id,
                                        Name = name,
                                        Theme = SanitizeTheme(raw.Theme),
                                        Rows = SanitizeRows(raw.Rows)
                                    });
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[CustomMapRepository] Failed to read '{path}': {ex.Message}");
                    _maps.Clear();
                    _nextMapNumber = 1;
                }
            }

            _loaded = true;
        }

        public static void ReloadFromDisk()
        {
            _loaded = false;
            EnsureLoaded();
        }

        public static CustomMapEntry GetMap(int index)
        {
            EnsureLoaded();
            if (index < 0 || index >= _maps.Count)
                return null;
            return CloneEntry(_maps[index]);
        }

        public static int FindIndexById(string id)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(id))
                return -1;

            for (int i = 0; i < _maps.Count; i++)
            {
                if (_maps[i].Id == id)
                    return i;
            }
            return -1;
        }

        public static CustomMapEntry CreateBlankDraft(SectorTheme theme = SectorTheme.PhosphorGreen)
        {
            EnsureLoaded();
            return new CustomMapEntry
            {
                Id = null,
                Name = PeekNextDefaultName(),
                Theme = SanitizeTheme(theme),
                Rows = CreateBlankRows(DefaultWidth, DefaultHeight)
            };
        }

        public static string PeekNextDefaultName()
        {
            EnsureLoaded();
            return $"{DefaultNamePrefix}{Mathf.Max(1, _nextMapNumber):00}";
        }

        public static bool UpsertAndSave(CustomMapEntry entry, out int savedIndex, out string savedPath)
        {
            EnsureLoaded();
            savedIndex = -1;
            savedPath = LibraryFilePath;

            if (entry == null)
                return false;

            string defaultName = PeekNextDefaultName();
            string cleanName = SanitizeName(entry.Name, defaultName);
            int existingIndex = !string.IsNullOrEmpty(entry.Id) ? FindIndexById(entry.Id) : -1;

            CustomMapEntry stored = new CustomMapEntry
            {
                Id = existingIndex >= 0 ? _maps[existingIndex].Id : (string.IsNullOrEmpty(entry.Id) ? GenerateId() : entry.Id),
                Name = cleanName,
                Theme = SanitizeTheme(entry.Theme),
                Rows = SanitizeRows(entry.Rows)
            };

            int prevNextMapNumber = _nextMapNumber;
            CustomMapEntry previousEntry = existingIndex >= 0 ? _maps[existingIndex] : null;

            if (existingIndex >= 0)
            {
                _maps[existingIndex] = stored;
                savedIndex = existingIndex;
            }
            else
            {
                if (TryParseDefaultMapNumber(cleanName, out int num) && num >= _nextMapNumber)
                    _nextMapNumber = num + 1;
                else if (cleanName == defaultName)
                    _nextMapNumber = Mathf.Max(1, _nextMapNumber) + 1;

                _maps.Add(stored);
                savedIndex = _maps.Count - 1;
            }

            if (SaveToDisk(out savedPath))
                return true;

            // Roll back in-memory mutation if persistence failed.
            if (existingIndex >= 0)
                _maps[existingIndex] = previousEntry;
            else
                _maps.RemoveAt(_maps.Count - 1);
            _nextMapNumber = prevNextMapNumber;
            savedIndex = -1;
            return false;
        }

        public static bool DeleteByIdAndSave(string id)
        {
            EnsureLoaded();
            int index = FindIndexById(id);
            if (index < 0)
                return false;

            CustomMapEntry removed = _maps[index];
            _maps.RemoveAt(index);
            if (SaveToDisk(out _))
                return true;

            _maps.Insert(index, removed);
            return false;
        }

        public static CustomMapEntry CloneEntry(CustomMapEntry entry)
        {
            if (entry == null)
                return null;

            return new CustomMapEntry
            {
                Id = entry.Id,
                Name = entry.Name,
                Theme = SanitizeTheme(entry.Theme),
                Rows = CloneRows(entry.Rows)
            };
        }

        public static string[] CloneRows(string[] rows)
        {
            if (rows == null || rows.Length == 0)
                return CreateBlankRows(DefaultWidth, DefaultHeight);

            string[] copy = new string[rows.Length];
            for (int i = 0; i < rows.Length; i++)
                copy[i] = rows[i] ?? string.Empty;
            return copy;
        }

        private static bool SaveToDisk(out string savedPath)
        {
            savedPath = LibraryFilePath;
            string tempPath = savedPath + ".tmp";

            try
            {
                string dir = Path.GetDirectoryName(savedPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                CustomMapLibraryData lib = new CustomMapLibraryData
                {
                    Version = CurrentSchemaVersion,
                    NextMapNumber = Mathf.Max(1, _nextMapNumber),
                    Maps = new List<CustomMapEntry>(_maps.Count)
                };

                for (int i = 0; i < _maps.Count; i++)
                    lib.Maps.Add(CloneEntry(_maps[i]));

                string json = JsonUtility.ToJson(lib, true);
#if UNITY_WEBGL && !UNITY_EDITOR
                File.WriteAllText(savedPath, json);
                WebGLPlatformBridge.SyncPersistentStorage();
#else
                File.WriteAllText(tempPath, json);

                if (File.Exists(savedPath))
                    File.Replace(tempPath, savedPath, null);
                else
                    File.Move(tempPath, savedPath);
#endif

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[CustomMapRepository] Failed to save '{savedPath}': {ex.Message}");
                try
                {
                    if (File.Exists(tempPath))
                        File.Delete(tempPath);
                }
                catch
                {
                    // Ignore temp cleanup failures.
                }
                return false;
            }
        }

        private static string[] CreateBlankRows(int width, int height)
        {
            width = Mathf.Clamp(width, MinWidth, MaxWidth);
            height = Mathf.Clamp(height, MinHeight, MaxHeight);

            string[] rows = new string[height];
            char[] buf = new char[width];

            for (int r = 0; r < height; r++)
            {
                bool isTopOrBottom = (r == 0 || r == height - 1);
                for (int c = 0; c < width; c++)
                {
                    bool isSide = (c == 0 || c == width - 1);
                    buf[c] = (isTopOrBottom || isSide) ? '#' : '.';
                }

                if (r == height - 2)
                {
                    buf[2] = 'S';
                    buf[width - 3] = 'E';
                }

                rows[r] = new string(buf);
            }

            return rows;
        }

        private static bool TryParseDefaultMapNumber(string name, out int number)
        {
            number = 0;
            if (string.IsNullOrEmpty(name))
                return false;

            string prefix = null;
            if (name.StartsWith(DefaultNamePrefix, StringComparison.Ordinal))
                prefix = DefaultNamePrefix;
            else if (name.StartsWith(LegacyNamePrefix, StringComparison.Ordinal))
                prefix = LegacyNamePrefix;
            else
                return false;

            string suffix = name.Substring(prefix.Length);
            if (suffix.Length == 0)
                return false;

            for (int i = 0; i < suffix.Length; i++)
            {
                if (suffix[i] < '0' || suffix[i] > '9')
                    return false;
            }

            return int.TryParse(suffix, out number) && number >= 1;
        }

        private static string GenerateId()
        {
            return Guid.NewGuid().ToString("N").Substring(0, 8);
        }
    }
}
