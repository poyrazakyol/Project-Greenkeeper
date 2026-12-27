using System;

namespace Greenkeeper.Gameplay
{
    public enum ShadowQualityLevel
    {
        Off,
        Hard,
        SoftLow,
        SoftHigh
    }

    /// <summary>
    /// Every M.10a/M.10b effect the settings menu will be able to switch (M.10c).
    /// Applied in one place: <see cref="LookController.ApplyOptions"/>.
    /// </summary>
    [Serializable]
    public struct VisualOptions
    {
        public ShadowQualityLevel Shadows;
        /// <summary>Multiplier on the blade densities in GrassRenderSettingsSO (0 = no blades).</summary>
        public float GrassDensity;
        public bool AmbientOcclusion;
        public bool Bloom;
        public bool Vignette;
        /// <summary>M.10b: strength of the wind on grass, leaves, flags and nets, 0–1 (0 = still).</summary>
        public float Wind;
        /// <summary>M.10b: amount of clippings, water, soil and wet paint, 0–1 (0 = none).</summary>
        public float WorkEffects;
        /// <summary>M.10b: volume of the work sounds (cutting, engine load, repair), 0–1.</summary>
        public float WorkSounds;

        public static VisualOptions Default => new VisualOptions
        {
            Shadows = ShadowQualityLevel.SoftHigh,
            GrassDensity = 1f,
            AmbientOcclusion = true,
            Bloom = true,
            Vignette = true,
            Wind = 1f,
            WorkEffects = 1f,
            WorkSounds = 1f
        };
    }
}
