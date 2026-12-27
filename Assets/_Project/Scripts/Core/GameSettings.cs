using System;

namespace Greenkeeper.Core
{
    public enum WindowModeOption
    {
        Fullscreen,
        Borderless,
        Windowed
    }

    public enum GraphicsPreset
    {
        Low,
        Medium,
        High,
        Custom
    }

    public enum ShadowQualityLevel
    {
        Off,
        Hard,
        SoftLow,
        SoftHigh
    }

    /// <summary>What a graphics preset sets (M.10c).</summary>
    [Serializable]
    public struct GraphicsValues
    {
        /// <summary>Multiplier on the blade densities in GrassRenderSettingsSO, 0–1.</summary>
        public float GrassDensity;
        public ShadowQualityLevel Shadows;
        /// <summary>MSAA samples: 1 (off), 2, 4 or 8.</summary>
        public int AntiAliasing;
        /// <summary>3D resolution as a share of the window, 0.5–1. The UI stays sharp.</summary>
        public float RenderScale;
        public bool AmbientOcclusion;
        public bool Bloom;
        public bool Vignette;
        /// <summary>0–100.</summary>
        public float Wind;
        /// <summary>Amount of clippings, water, soil and wet paint, 0–100.</summary>
        public float WorkEffects;
    }

    /// <summary>
    /// Player settings (M.8b, extended in M.10c): kept in their own file,
    /// separate from the save slot — they belong to the machine, not to a
    /// career. Plain data; limits, defaults and presets live in
    /// <see cref="SettingsDefinitionSO"/>.
    /// </summary>
    [Serializable]
    public struct GameSettings
    {
        // ---- display ----
        /// <summary>0 × 0 = the native resolution of the monitor the window is on.</summary>
        public int ResolutionWidth;
        public int ResolutionHeight;
        public WindowModeOption WindowMode;
        public bool VSync;
        /// <summary>Frames per second; 0 = no limit. Ignored while VSync is on.</summary>
        public int FrameLimit;
        /// <summary>0–100; 50 = the look as designed.</summary>
        public float Brightness;
        /// <summary>1 = the designed UI size.</summary>
        public float UiScale;

        // ---- graphics ----
        public GraphicsPreset Preset;
        public GraphicsValues Graphics;

        // ---- sound (0–100) ----
        public float MasterVolume;
        public float MusicVolume;
        public float EffectsVolume;
        public float AmbienceVolume;
        public float InterfaceVolume;
        public bool MuteInBackground;

        // ---- gameplay ----
        /// <summary>First-person vertical field of view, degrees.</summary>
        public float FieldOfViewDeg;
        /// <summary>Multiplier on the mouse-look base sensitivity.</summary>
        public float MouseSensitivity;
        public bool InvertY;
        /// <summary>0–100; 100 = the designed amount.</summary>
        public float CameraShake;
        public bool ShowKeyHints;
        /// <summary>Pitch view: false = shown while the key is held, true = one press opens, the next closes.</summary>
        public bool PitchViewToggle;
    }

    /// <summary>Limits, defaults and presets for <see cref="GameSettings"/>; pure (EditMode tested).</summary>
    public struct SettingsLimits
    {
        public const float PercentMax = 100f;

        public float FovMin, FovMax, FovDefault;
        public float SensitivityMin, SensitivityMax, SensitivityDefault;
        public float VolumeMin, VolumeMax, VolumeDefault;
        public float UiScaleMin, UiScaleMax;
        public float RenderScaleMin;
        public GraphicsValues Low, Medium, High;

        /// <summary>First start: today's look (High) and VSync on.</summary>
        public GameSettings Defaults => new GameSettings
        {
            WindowMode = WindowModeOption.Borderless,
            VSync = true,
            FrameLimit = 0,
            Brightness = 50f,
            UiScale = 1f,
            Preset = GraphicsPreset.High,
            Graphics = High,
            MasterVolume = VolumeDefault,
            MusicVolume = VolumeDefault,
            EffectsVolume = VolumeDefault,
            AmbienceVolume = VolumeDefault,
            InterfaceVolume = VolumeDefault,
            MuteInBackground = false,
            FieldOfViewDeg = FovDefault,
            MouseSensitivity = SensitivityDefault,
            InvertY = false,
            CameraShake = PercentMax,
            ShowKeyHints = true,
            PitchViewToggle = false
        };

        public GraphicsValues ValuesOf(GraphicsPreset preset) =>
            preset == GraphicsPreset.Low ? Low : preset == GraphicsPreset.Medium ? Medium : High;

        /// <summary>Switches to a preset. Custom keeps the current values.</summary>
        public GameSettings WithPreset(GameSettings s, GraphicsPreset preset)
        {
            s.Preset = preset;
            if (preset != GraphicsPreset.Custom)
            {
                s.Graphics = ValuesOf(preset);
            }
            return s;
        }

        /// <summary>Changes single graphics values: the preset becomes Custom, or the one they match.</summary>
        public GameSettings WithGraphics(GameSettings s, GraphicsValues values)
        {
            s.Graphics = values;
            s.Preset = values.Equals(High) ? GraphicsPreset.High
                : values.Equals(Medium) ? GraphicsPreset.Medium
                : values.Equals(Low) ? GraphicsPreset.Low
                : GraphicsPreset.Custom;
            return s;
        }

        /// <summary>
        /// Brings every value into range on its own: one damaged field never
        /// resets the others. NaN/∞ and unknown choices become the default. A
        /// named preset always carries the preset's own values.
        /// </summary>
        public GameSettings Clamp(GameSettings s)
        {
            GameSettings d = Defaults;
            if (s.ResolutionWidth < 640 || s.ResolutionHeight < 480 || s.ResolutionWidth > 16384 || s.ResolutionHeight > 16384)
            {
                s.ResolutionWidth = s.ResolutionHeight = 0;
            }
            s.WindowMode = Known(s.WindowMode, d.WindowMode);
            s.FrameLimit = s.FrameLimit == 0 || (s.FrameLimit >= 30 && s.FrameLimit <= 1000) ? s.FrameLimit : d.FrameLimit;
            s.Brightness = Percent(s.Brightness, d.Brightness);
            s.UiScale = ClampOr(s.UiScale, UiScaleMin, UiScaleMax, d.UiScale);
            s.Preset = Known(s.Preset, d.Preset);
            s.Graphics = s.Preset == GraphicsPreset.Custom ? Clamp(s.Graphics) : ValuesOf(s.Preset);
            s.MasterVolume = Volume(s.MasterVolume);
            s.MusicVolume = Volume(s.MusicVolume);
            s.EffectsVolume = Volume(s.EffectsVolume);
            s.AmbienceVolume = Volume(s.AmbienceVolume);
            s.InterfaceVolume = Volume(s.InterfaceVolume);
            s.FieldOfViewDeg = ClampOr(s.FieldOfViewDeg, FovMin, FovMax, FovDefault);
            s.MouseSensitivity = ClampOr(s.MouseSensitivity, SensitivityMin, SensitivityMax, SensitivityDefault);
            s.CameraShake = Percent(s.CameraShake, d.CameraShake);
            return s;
        }

        private GraphicsValues Clamp(GraphicsValues g)
        {
            g.GrassDensity = ClampOr(g.GrassDensity, 0f, 1f, High.GrassDensity);
            g.Shadows = Known(g.Shadows, High.Shadows);
            if (g.AntiAliasing != 1 && g.AntiAliasing != 2 && g.AntiAliasing != 4 && g.AntiAliasing != 8)
            {
                g.AntiAliasing = High.AntiAliasing;
            }
            g.RenderScale = ClampOr(g.RenderScale, RenderScaleMin, 1f, High.RenderScale);
            g.Wind = Percent(g.Wind, High.Wind);
            g.WorkEffects = Percent(g.WorkEffects, High.WorkEffects);
            return g;
        }

        private float Volume(float value) => ClampOr(value, VolumeMin, VolumeMax, VolumeDefault);

        private static float Percent(float value, float fallback) => ClampOr(value, 0f, PercentMax, fallback);

        private static T Known<T>(T value, T fallback) where T : struct, Enum =>
            Enum.IsDefined(typeof(T), value) ? value : fallback;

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
