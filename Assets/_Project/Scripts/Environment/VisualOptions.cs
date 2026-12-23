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
    /// Every M.10a effect the settings menu will be able to switch (M.10c).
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

        public static VisualOptions Default => new VisualOptions
        {
            Shadows = ShadowQualityLevel.SoftHigh,
            GrassDensity = 1f,
            AmbientOcclusion = true,
            Bloom = true,
            Vignette = true
        };
    }
}
