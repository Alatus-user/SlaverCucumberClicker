using System;
using System.IO;
using UnityEngine;

namespace CucumberClicker
{
    /// <summary>What goes in save.json.</summary>
    [Serializable]
    public class SaveData
    {
        public int saveVersion;
        public long lastSeenUtcTicks;
        public GameState state;
    }

    /// <summary>
    /// JSON save (gamerule 5). Writes save.tmp, keeps the previous good file as save.bak, then moves
    /// the new one into place, so a kill mid-write never loses both. Loading falls back to the backup.
    /// Settings stay in PlayerPrefs (SoundSettings, RemoveAds).
    /// </summary>
    public class SaveSystem
    {
        public const int CurrentVersion = 1;

        private readonly string path, tempPath, backupPath;

        public SaveSystem(string directory)
        {
            path = Path.Combine(directory, "save.json");
            tempPath = Path.Combine(directory, "save.tmp");
            backupPath = Path.Combine(directory, "save.bak");
        }

        public static SaveSystem Default => new SaveSystem(Application.persistentDataPath);

        public bool Exists => File.Exists(path) || File.Exists(backupPath);

        public static string ToJson(GameState state, bool pretty = false) => JsonUtility.ToJson(new SaveData
        {
            saveVersion = CurrentVersion,
            lastSeenUtcTicks = TimeService.UtcNowTicks,
            state = state,
        }, pretty);

        public void Save(GameState state)
        {
            File.WriteAllText(tempPath, ToJson(state));
            if (File.Exists(path))
            {
                File.Copy(path, backupPath, true);
                File.Delete(path);
            }
            File.Move(tempPath, path);
        }

        /// <summary>Null if there's no save or neither file can be read.</summary>
        public SaveData Load()
        {
            SaveData data = TryRead(path);
            if (data != null) return data;

            data = TryRead(backupPath);
            if (data != null) Debug.LogWarning("save.json was missing or broken; loaded save.bak.");
            return data;
        }

        public string RawJson => File.Exists(path) ? File.ReadAllText(path) : null;

        public void Delete()
        {
            foreach (string file in new[] { path, tempPath, backupPath })
                if (File.Exists(file)) File.Delete(file);
        }

        private static SaveData TryRead(string file)
        {
            if (!File.Exists(file)) return null;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(file));
                if (data?.state == null) return null;
                Migrate(data);
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Couldn't read {Path.GetFileName(file)}: {e.Message}");
                return null;
            }
        }

        /// <summary>Upgrades older saves. Missing fields load as 0/empty; unknown ids are ignored by the game.</summary>
        private static void Migrate(SaveData data)
        {
            GameState s = data.state;
            s.jars ??= new System.Collections.Generic.List<JarState>();
            s.pickles ??= new System.Collections.Generic.List<PickleStack>();
            s.upgradeLevels ??= new System.Collections.Generic.List<UpgradeLevel>();
            s.announcedItems ??= new System.Collections.Generic.List<string>();
            s.stats ??= new LifetimeStats();
            s.unlockedSkins ??= new System.Collections.Generic.List<string>();
            s.wornSkin ??= "";
            if (s.rebirthLevel < 0) s.rebirthLevel = 0;
            // Version 1 is the first one; future steps go here: if (data.saveVersion < 2) { ... }
            data.saveVersion = CurrentVersion;
        }

        /// <summary>
        /// Seconds since the save, or 0 if the device clock moved backwards (the guard in gamerule 4).
        /// </summary>
        public static double ElapsedSeconds(long lastSeenUtcTicks, long nowTicks)
        {
            if (lastSeenUtcTicks <= 0) return 0;
            long delta = nowTicks - lastSeenUtcTicks;
            if (delta < 0)
            {
                Debug.LogWarning("Device clock is earlier than the last save; ignoring the time away.");
                return 0;
            }
            return (double)delta / TimeSpan.TicksPerSecond;
        }
    }
}
