using UnityEngine;

namespace Greenkeeper.Core
{
    /// <summary>
    /// Ranges, defaults and graphics presets of the player settings (M.8b,
    /// M.10c; data in an SO, rule 4). FOV 50–80, default 60 = the first-person
    /// lens the scene builder sets. "High" is the look approved in M.10a/b and
    /// the first-start preset; the others go below it.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Settings Definition", fileName = "Settings_New")]
    public sealed class SettingsDefinitionSO : ScriptableObject
    {
        [Header("Field of view (degrees, vertical)")]
        public float fovMin = 50f;
        public float fovMax = 80f;
        public float fovDefault = 60f;

        [Header("Mouse sensitivity (multiplier on MouseLook's base)")]
        public float sensitivityMin = 0.2f;
        public float sensitivityMax = 3f;
        public float sensitivityDefault = 1f;

        [Header("Volumes (0–100)")]
        public float volumeMin = 0f;
        public float volumeMax = 100f;
        public float volumeDefault = 100f;

        [Header("Display (M.10c)")]
        [Tooltip("Exposure change at the ends of the brightness bar (EV); the middle is the designed look.")]
        [Min(0f)] public float brightnessRangeEv = 1f;
        [Tooltip("UI sizes the player can pick; 1 = designed size.")]
        public float[] uiScales = { 0.8f, 0.9f, 1f, 1.1f, 1.25f };
        [Tooltip("Frame limits the player can pick; 0 = no limit.")]
        public int[] frameLimits = { 30, 60, 90, 120, 144, 165, 240, 0 };
        [Range(0.1f, 1f)] public float renderScaleMin = 0.5f;

        [Header("Graphics presets (M.10c)")]
        public GraphicsValues low = new GraphicsValues
        {
            GrassDensity = 0.4f, Shadows = ShadowQualityLevel.Hard, AntiAliasing = 2, RenderScale = 0.8f,
            AmbientOcclusion = false, Bloom = false, Vignette = false, Wind = 50f, WorkEffects = 50f
        };
        public GraphicsValues medium = new GraphicsValues
        {
            GrassDensity = 0.7f, Shadows = ShadowQualityLevel.SoftLow, AntiAliasing = 4, RenderScale = 1f,
            AmbientOcclusion = false, Bloom = true, Vignette = true, Wind = 100f, WorkEffects = 100f
        };
        public GraphicsValues high = new GraphicsValues
        {
            GrassDensity = 1f, Shadows = ShadowQualityLevel.SoftHigh, AntiAliasing = 4, RenderScale = 1f,
            AmbientOcclusion = true, Bloom = true, Vignette = true, Wind = 100f, WorkEffects = 100f
        };

        public SettingsLimits ToLimits() => new SettingsLimits
        {
            FovMin = fovMin, FovMax = fovMax, FovDefault = fovDefault,
            SensitivityMin = sensitivityMin, SensitivityMax = sensitivityMax, SensitivityDefault = sensitivityDefault,
            VolumeMin = volumeMin, VolumeMax = volumeMax, VolumeDefault = volumeDefault,
            UiScaleMin = Mathf.Min(uiScales), UiScaleMax = Mathf.Max(uiScales),
            RenderScaleMin = renderScaleMin,
            Low = low, Medium = medium, High = high
        };
    }
}
