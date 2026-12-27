using System;
using Greenkeeper.Core;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Every visual effect the settings menu can switch (M.10a–c).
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
        /// <summary>M.10c: MSAA samples (1, 2, 4, 8).</summary>
        public int AntiAliasing;
        /// <summary>M.10c: 3D resolution as a share of the window, 0.5–1.</summary>
        public float RenderScale;
        /// <summary>M.10c: exposure change on top of the time of day (EV).</summary>
        public float BrightnessEv;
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
            AntiAliasing = 4,
            RenderScale = 1f,
            Wind = 1f,
            WorkEffects = 1f,
            WorkSounds = 1f
        };

        /// <summary>Player settings → options (M.10c).</summary>
        public static VisualOptions From(in GameSettings s, float brightnessRangeEv) => new VisualOptions
        {
            Shadows = s.Graphics.Shadows,
            GrassDensity = s.Graphics.GrassDensity,
            AmbientOcclusion = s.Graphics.AmbientOcclusion,
            Bloom = s.Graphics.Bloom,
            Vignette = s.Graphics.Vignette,
            AntiAliasing = s.Graphics.AntiAliasing,
            RenderScale = s.Graphics.RenderScale,
            BrightnessEv = (s.Brightness / 50f - 1f) * brightnessRangeEv,
            Wind = s.Graphics.Wind / 100f,
            WorkEffects = s.Graphics.WorkEffects / 100f,
            WorkSounds = 1f // the volume is the mixer's Effects group
        };
    }
}
