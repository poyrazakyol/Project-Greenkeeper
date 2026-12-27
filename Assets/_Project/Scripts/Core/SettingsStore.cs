using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Greenkeeper.Core
{
    /// <summary>
    /// Settings file (M.10c): settings.json beside, not inside, the save
    /// folder. A missing file reads as defaults, an unreadable one too (with a
    /// warning); a missing or damaged field falls back on its own. Values are
    /// clamped on load and on save. The three values M.8b kept in PlayerPrefs
    /// are moved into the file once. Path and prefix are parameters so tests
    /// never touch the player's own settings.
    /// </summary>
    public static class SettingsStore
    {
        public const string FileName = "settings.json";
        public const string LegacyPrefix = "gk.settings.";
        private const string LegacyFov = "fov";
        private const string LegacySensitivity = "sensitivity";
        private const string LegacyVolume = "volume";

        [Serializable]
        private sealed class SettingsFile
        {
            public int version = 1;
            public GameSettings settings;
        }

        public static string DefaultPath => Path.Combine(Application.persistentDataPath, FileName);

        public static GameSettings Load(in SettingsLimits limits, string path = null, string legacyPrefix = LegacyPrefix)
        {
            path = path ?? DefaultPath;
            var file = new SettingsFile { settings = limits.Defaults };
            try
            {
                if (File.Exists(path))
                {
                    // Fields the file does not mention keep their defaults.
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(path, Encoding.UTF8), file);
                }
                else if (ReadLegacy(ref file.settings, legacyPrefix))
                {
                    if (Write(file, limits, path))
                    {
                        DeleteLegacy(legacyPrefix);
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                Debug.LogWarning($"[Settings] {FileName} could not be read, defaults are used: {e.Message}");
                file.settings = limits.Defaults;
            }
            return limits.Clamp(file.settings);
        }

        /// <summary>Clamps and writes; returns what the game should use. A failed write only warns.</summary>
        public static GameSettings Save(GameSettings settings, in SettingsLimits limits, string path = null)
        {
            var file = new SettingsFile { settings = limits.Clamp(settings) };
            Write(file, limits, path ?? DefaultPath);
            return file.settings;
        }

        private static bool Write(SettingsFile file, in SettingsLimits limits, string path)
        {
            file.settings = limits.Clamp(file.settings);
            try
            {
                AtomicFileWriter.Write(path, new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(file, true)));
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Settings] {FileName} could not be written: {e.Message}");
                return false;
            }
        }

        private static bool ReadLegacy(ref GameSettings s, string prefix)
        {
            if (!PlayerPrefs.HasKey(prefix + LegacyFov))
            {
                return false;
            }
            s.FieldOfViewDeg = PlayerPrefs.GetFloat(prefix + LegacyFov, s.FieldOfViewDeg);
            s.MouseSensitivity = PlayerPrefs.GetFloat(prefix + LegacySensitivity, s.MouseSensitivity);
            s.MasterVolume = PlayerPrefs.GetFloat(prefix + LegacyVolume, s.MasterVolume);
            return true;
        }

        public static void DeleteLegacy(string prefix = LegacyPrefix)
        {
            PlayerPrefs.DeleteKey(prefix + LegacyFov);
            PlayerPrefs.DeleteKey(prefix + LegacySensitivity);
            PlayerPrefs.DeleteKey(prefix + LegacyVolume);
            PlayerPrefs.Save();
        }
    }
}
