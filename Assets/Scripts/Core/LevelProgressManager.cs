using UnityEngine;

namespace Phosphor94
{
    /// <summary>
    /// Persistent progression tracker for unlocked and cleared sectors plus best full-run time.
    /// Always reads/writes through PlayerPrefs for safety when Domain Reload is disabled.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class LevelProgressManager
    {
        private const string HighestUnlockedKey = "BotRush_HighestUnlocked";
        private const string ClearedMaskKey = "BotRush_ClearedMask";
        private const string BestRunTimeKey = "BotRush_BestRunTime";
        private const string LegacyBestTimeKey = "Phosphor94_BestTime";
        private const string SectorStarsKeyPrefix = "BotRush_SectorStars_";

        public const int StarsPerSector = 3;

        public static int PendingStartSector { get; set; } = 0;

        public static int TotalSectors => SectorBuilder.TotalSectors;

        public static int HighestUnlockedSector =>
            Mathf.Clamp(PlayerPrefs.GetInt(HighestUnlockedKey, 0), 0, Mathf.Max(0, TotalSectors - 1));

        public static int ClearedMask => PlayerPrefs.GetInt(ClearedMaskKey, 0);

        public static int ClearedCount
        {
            get
            {
                int mask = ClearedMask;
                int count = 0;
                int total = TotalSectors;
                for (int i = 0; i < total; i++)
                {
                    if ((mask & (1 << i)) != 0) count++;
                }
                return count;
            }
        }

        public static int UnlockedCount => Mathf.Clamp(HighestUnlockedSector + 1, 1, Mathf.Max(1, TotalSectors));

        public static bool IsSectorUnlocked(int index)
        {
            if (index < 0 || index >= TotalSectors) return false;
            return index == 0 || index <= HighestUnlockedSector;
        }

        public static bool IsSectorCleared(int index)
        {
            if (index < 0 || index >= TotalSectors) return false;
            return (ClearedMask & (1 << index)) != 0;
        }

        public static void MarkSectorCleared(int index)
        {
            int total = TotalSectors;
            if (index < 0 || index >= total) return;

            int newMask = ClearedMask | (1 << index);
            PlayerPrefs.SetInt(ClearedMaskKey, newMask);

            int nextUnlock = Mathf.Min(index + 1, total - 1);
            int highest = Mathf.Max(HighestUnlockedSector, nextUnlock);
            PlayerPrefs.SetInt(HighestUnlockedKey, highest);
            PlayerPrefs.Save();
        }

        public static float GetBestRunTime()
        {
            if (PlayerPrefs.HasKey(BestRunTimeKey))
                return PlayerPrefs.GetFloat(BestRunTimeKey, -1f);

            if (PlayerPrefs.HasKey(LegacyBestTimeKey))
                return PlayerPrefs.GetFloat(LegacyBestTimeKey, -1f);

            return -1f;
        }

        public static bool TryRecordBestRunTime(float time)
        {
            if (time <= 0f) return false;
            float best = GetBestRunTime();
            if (best < 0f || time < best)
            {
                PlayerPrefs.SetFloat(BestRunTimeKey, time);
                PlayerPrefs.Save();
                return true;
            }
            return false;
        }

        public static int TotalCollectedStars
        {
            get
            {
                int sum = 0;
                int total = TotalSectors;
                for (int i = 0; i < total; i++)
                    sum += GetSectorStars(i);
                return sum;
            }
        }

        public static int TotalPossibleStars => TotalSectors * StarsPerSector;

        public static int GetSectorStars(int index)
        {
            if (index < 0 || index >= TotalSectors) return 0;
            return Mathf.Clamp(PlayerPrefs.GetInt(SectorStarsKeyPrefix + index, 0), 0, StarsPerSector);
        }

        public static void RecordSectorStars(int index, int stars)
        {
            if (index < 0 || index >= TotalSectors) return;
            int clamped = Mathf.Clamp(stars, 0, StarsPerSector);
            int current = GetSectorStars(index);
            if (clamped > current)
            {
                PlayerPrefs.SetInt(SectorStarsKeyPrefix + index, clamped);
                PlayerPrefs.Save();
            }
        }

        public static void UnlockAllSectors()
        {
            PlayerPrefs.SetInt(HighestUnlockedKey, Mathf.Max(0, TotalSectors - 1));
            PlayerPrefs.Save();
        }

        public static void ResetProgress()
        {
            PlayerPrefs.SetInt(HighestUnlockedKey, 0);
            PlayerPrefs.SetInt(ClearedMaskKey, 0);
            PlayerPrefs.SetFloat(BestRunTimeKey, -1f);
            if (PlayerPrefs.HasKey(LegacyBestTimeKey))
                PlayerPrefs.DeleteKey(LegacyBestTimeKey);
            int total = TotalSectors;
            for (int i = 0; i < total; i++)
            {
                PlayerPrefs.DeleteKey(SectorStarsKeyPrefix + i);
            }
            PendingStartSector = 0;
            PlayerPrefs.Save();
        }
    }
}
