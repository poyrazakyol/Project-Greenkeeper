using UnityEngine;

namespace Greenkeeper.Core
{
    /// <summary>
    /// PlayerPrefs persistence of <see cref="GameSettings"/> (M.8b). Missing
    /// or damaged keys read as defaults; values are clamped on load and on
    /// save. The key prefix is a parameter so tests never touch the game's
    /// own keys.
    /// </summary>
    public static class SettingsStore
    {
        public const string DefaultPrefix = "gk.settings.";
        private const string FovKey = "fov";
        private const string SensitivityKey = "sensitivity";
        private const string VolumeKey = "volume";

        public static GameSettings Load(in SettingsLimits limits, string prefix = DefaultPrefix)
        {
            GameSettings d = limits.Defaults;
            return limits.Clamp(new GameSettings
            {
                FieldOfViewDeg = PlayerPrefs.GetFloat(prefix + FovKey, d.FieldOfViewDeg),
                MouseSensitivity = PlayerPrefs.GetFloat(prefix + SensitivityKey, d.MouseSensitivity),
                MasterVolume = PlayerPrefs.GetFloat(prefix + VolumeKey, d.MasterVolume)
            });
        }

        /// <summary>Clamps, writes and flushes; returns what was stored.</summary>
        public static GameSettings Save(GameSettings settings, in SettingsLimits limits, string prefix = DefaultPrefix)
        {
            GameSettings s = limits.Clamp(settings);
            PlayerPrefs.SetFloat(prefix + FovKey, s.FieldOfViewDeg);
            PlayerPrefs.SetFloat(prefix + SensitivityKey, s.MouseSensitivity);
            PlayerPrefs.SetFloat(prefix + VolumeKey, s.MasterVolume);
            PlayerPrefs.Save();
            return s;
        }

        public static void Delete(string prefix = DefaultPrefix)
        {
            PlayerPrefs.DeleteKey(prefix + FovKey);
            PlayerPrefs.DeleteKey(prefix + SensitivityKey);
            PlayerPrefs.DeleteKey(prefix + VolumeKey);
        }
    }
}
