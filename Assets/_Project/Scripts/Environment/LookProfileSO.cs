using System;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>Light, sky and fog at one time of day.</summary>
    [Serializable]
    public struct LookKey
    {
        [Tooltip("DayClock.Time01: 0 = morning, 1 = end of the evening.")]
        [Range(0f, 1f)] public float time01;

        [Header("Sun")]
        [Range(1f, 89f)] public float sunElevationDeg;
        [Tooltip("Compass direction the sun stands in: 0 = +Z, 90 = +X.")]
        public float sunAzimuthDeg;
        public Color sunColor;
        [Min(0f)] public float sunIntensity;
        [Range(0f, 1f)] public float shadowStrength;

        [Header("Ambient (trilight)")]
        public Color ambientSky;
        public Color ambientEquator;
        public Color ambientGround;

        [Header("Sky")]
        [Tooltip("Multiplies the whole sky and the fog, so tonemapping does not grey them.")]
        [Range(0f, 3f)] public float skyBrightness;
        public Color skyTop;
        public Color skyHorizon;
        [Tooltip("How fast the horizon colour gives way to the top colour. Higher = a lower, tighter band; at sunset this keeps orange from mixing into the blue as purple.")]
        [Range(1f, 16f)] public float horizonFalloff;
        [Tooltip("Halo around the sun.")]
        public Color sunGlow;
        public Color cloudColor;
        [Range(0f, 1f)] public float cloudCover;
        [Tooltip("Far hills on the horizon (mixed toward the horizon colour).")]
        public Color hillColor;

        [Header("Fog")]
        public Color fogColor;
        [Tooltip("Exponential-squared density.")]
        [Range(0f, 0.03f)] public float fogDensity;

        [Header("Grade")]
        [Range(-2f, 2f)] public float exposureEv;
        [Range(-50f, 50f)] public float contrast;
        [Range(-50f, 50f)] public float saturation;
        [Range(-50f, 50f)] public float temperature;
        [Range(0f, 2f)] public float bloomIntensity;
        [Range(0f, 0.5f)] public float vignette;

        [Header("Floodlights")]
        [Tooltip("Lamp glow, 0 = off. Their light on the pitch is part of the ambient above.")]
        [Range(0f, 1f)] public float floodlights;

        public static LookKey Lerp(in LookKey a, in LookKey b, float t)
        {
            return new LookKey
            {
                time01 = Mathf.Lerp(a.time01, b.time01, t),
                sunElevationDeg = Mathf.Lerp(a.sunElevationDeg, b.sunElevationDeg, t),
                sunAzimuthDeg = Mathf.Lerp(a.sunAzimuthDeg, b.sunAzimuthDeg, t),
                sunColor = Color.Lerp(a.sunColor, b.sunColor, t),
                sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
                shadowStrength = Mathf.Lerp(a.shadowStrength, b.shadowStrength, t),
                ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t),
                ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t),
                ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t),
                skyBrightness = Mathf.Lerp(a.skyBrightness, b.skyBrightness, t),
                skyTop = Color.Lerp(a.skyTop, b.skyTop, t),
                skyHorizon = Color.Lerp(a.skyHorizon, b.skyHorizon, t),
                horizonFalloff = Mathf.Lerp(a.horizonFalloff, b.horizonFalloff, t),
                sunGlow = Color.Lerp(a.sunGlow, b.sunGlow, t),
                cloudColor = Color.Lerp(a.cloudColor, b.cloudColor, t),
                cloudCover = Mathf.Lerp(a.cloudCover, b.cloudCover, t),
                hillColor = Color.Lerp(a.hillColor, b.hillColor, t),
                fogColor = Color.Lerp(a.fogColor, b.fogColor, t),
                fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t),
                exposureEv = Mathf.Lerp(a.exposureEv, b.exposureEv, t),
                contrast = Mathf.Lerp(a.contrast, b.contrast, t),
                saturation = Mathf.Lerp(a.saturation, b.saturation, t),
                temperature = Mathf.Lerp(a.temperature, b.temperature, t),
                bloomIntensity = Mathf.Lerp(a.bloomIntensity, b.bloomIntensity, t),
                vignette = Mathf.Lerp(a.vignette, b.vignette, t),
                floodlights = Mathf.Lerp(a.floodlights, b.floodlights, t),
            };
        }
    }

    /// <summary>
    /// The stadium's look over the day (M.10a): light, sky, fog and colour
    /// grade keyed on DayClock.Time01. All tuning lives here (rule 4);
    /// <see cref="LookController"/> only applies it.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Look Profile", fileName = "Look_New")]
    public sealed class LookProfileSO : ScriptableObject
    {
        [Tooltip("Sorted by time01. Values between two keys are eased, so the day has no visible corners.")]
        public LookKey[] keys = Array.Empty<LookKey>();

        [Header("Constant over the day")]
        [Range(0.5f, 2f)] public float bloomThreshold = 1.05f;
        [Range(0f, 1f)] public float bloomScatter = 0.62f;
        [Tooltip("Emission of a fully lit floodlight lamp (HDR multiplier).")]
        [Min(0f)] public float floodlightEmission = 9f;

        public LookKey Evaluate(float time01)
        {
            if (keys == null || keys.Length == 0)
            {
                return default;
            }
            if (time01 <= keys[0].time01)
            {
                return keys[0];
            }
            for (int i = 1; i < keys.Length; i++)
            {
                if (time01 < keys[i].time01)
                {
                    float span = Mathf.Max(keys[i].time01 - keys[i - 1].time01, 1e-4f);
                    return LookKey.Lerp(keys[i - 1], keys[i], Mathf.SmoothStep(0f, 1f, (time01 - keys[i - 1].time01) / span));
                }
            }
            return keys[keys.Length - 1];
        }
    }
}
