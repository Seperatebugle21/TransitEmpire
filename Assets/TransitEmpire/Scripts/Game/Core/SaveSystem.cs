using System;
using System.IO;
using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Persists the game to Application.persistentDataPath. Writes are atomic (temp file, then
    /// replace) and the previous save is kept as a backup, so a crash or power loss mid-write can
    /// never destroy progress. Settings live in their own file and survive "New World".
    /// </summary>
    public static class SaveSystem
    {
        private static string Dir => Application.persistentDataPath;
        private static string SavePath => Path.Combine(Dir, "transit_empire_save.json");
        private static string BackupPath => Path.Combine(Dir, "transit_empire_save.bak");
        private static string SettingsPath => Path.Combine(Dir, "transit_empire_settings.json");

        public static bool HasSave => File.Exists(SavePath) || File.Exists(BackupPath);

        public static void Save(GameSimulation sim)
        {
            try
            {
                string json = SaveSerializer.Serialize(sim.CreateSave(DateTime.UtcNow));
                WriteAtomic(SavePath, json, BackupPath);
            }
            catch (Exception e)
            {
                Debug.LogError($"[TransitEmpire] Save failed: {e}");
            }
        }

        /// <summary>Loads the save, falling back to the backup if the main file is unreadable.</summary>
        public static SaveData Load()
        {
            foreach (string path in new[] { SavePath, BackupPath })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    return SaveSerializer.Deserialize(File.ReadAllText(path));
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[TransitEmpire] Could not read {Path.GetFileName(path)}: {e.Message}");
                }
            }
            return null;
        }

        /// <summary>
        /// Keeps a copy of a save that could not be restored, before a fresh world overwrites it,
        /// so progress can always be recovered (e.g. by a later update).
        /// </summary>
        public static void Quarantine()
        {
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
            foreach (string path in new[] { SavePath, BackupPath })
            {
                try
                {
                    if (File.Exists(path)) File.Copy(path, path + ".rescued-" + stamp, true);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[TransitEmpire] Could not keep a copy of {Path.GetFileName(path)}: {e.Message}");
                }
            }
        }

        public static void Delete()
        {
            TryDelete(SavePath);
            TryDelete(BackupPath);
        }

        public static SettingsData LoadSettings()
        {
            try
            {
                return File.Exists(SettingsPath) ? SaveSerializer.DeserializeSettings(File.ReadAllText(SettingsPath)) : new SettingsData();
            }
            catch (Exception)
            {
                return new SettingsData();
            }
        }

        public static void SaveSettings(SettingsData settings)
        {
            try { WriteAtomic(SettingsPath, SaveSerializer.SerializeSettings(settings), null); }
            catch (Exception e) { Debug.LogError($"[TransitEmpire] Settings save failed: {e}"); }
        }

        private static void WriteAtomic(string path, string contents, string backup)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, contents);
            if (File.Exists(path))
            {
                if (backup != null) File.Copy(path, backup, true);
                File.Delete(path);
            }
            File.Move(temp, path);
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (Exception e) { Debug.LogWarning($"[TransitEmpire] Could not delete {path}: {e.Message}"); }
        }
    }
}
