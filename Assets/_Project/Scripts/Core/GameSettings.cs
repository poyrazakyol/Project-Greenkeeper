using System;

namespace Greenkeeper.Core
{
    /// <summary>
    /// Player settings (M.8b): kept in PlayerPrefs, separate from the save
    /// slot — they belong to the machine, not to a career. Plain data; the
    /// limits and defaults live in <see cref="SettingsDefinitionSO"/>.
    /// </summary>
    [Serializable]
    public struct GameSettings
    {
        /// <summary>First-person vertical field of view, degrees.</summary>
        public float FieldOfViewDeg;
        /// <summary>Multiplier on the mouse-look base sensitivity.</summary>
        public float MouseSensitivity;
        /// <summary>Master volume, 0–100 (AudioListener.volume = value / 100).</summary>
        public float MasterVolume;
    }

    /// <summary>Limits + defaults for <see cref="GameSettings"/>; pure (EditMode tested).</summary>
    public struct SettingsLimits
    {
        public float FovMin, FovMax, FovDefault;
        public float SensitivityMin, SensitivityMax, SensitivityDefault;
        public float VolumeMin, VolumeMax, VolumeDefault;

        public GameSettings Defaults => new GameSettings
        {
            FieldOfViewDeg = FovDefault,
            MouseSensitivity = SensitivityDefault,
            MasterVolume = VolumeDefault
        };

        /// <summary>Clamps every value into range; NaN/∞ (damaged prefs) fall back to the default.</summary>
        public GameSettings Clamp(GameSettings s)
        {
            return new GameSettings
            {
                FieldOfViewDeg = ClampOr(s.FieldOfViewDeg, FovMin, FovMax, FovDefault),
                MouseSensitivity = ClampOr(s.MouseSensitivity, SensitivityMin, SensitivityMax, SensitivityDefault),
                MasterVolume = ClampOr(s.MasterVolume, VolumeMin, VolumeMax, VolumeDefault)
            };
        }

        private static float ClampOr(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return Math.Min(Math.Max(fallback, min), max);
            }
            return Math.Min(Math.Max(value, min), max);
        }
    }
}
