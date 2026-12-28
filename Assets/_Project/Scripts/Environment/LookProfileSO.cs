using System;
using Greenkeeper.Core;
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

    /// <summary>What a weather does to the light of the hour (M.10d).</summary>
    [Serializable]
    public struct WeatherLook
    {
        [Tooltip("Sky, clouds, hills and fog lose their colour and keep their brightness.")]
        [Range(0f, 1f)] public float overcast;
        [Tooltip("Multiplier on the sky and fog brightness.")]
        [Range(0.2f, 1.5f)] public float sky;
        [Range(0f, 1.5f)] public float sun;
        [Range(0f, 1f)] public float shadow;
        [Range(0.5f, 1.5f)] public float ambient;
        [Tooltip("Added to the cloud cover of the hour.")]
        [Range(-1f, 1f)] public float cloudCover;
        [Tooltip("Multiplier on the fog density.")]
        [Range(0f, 6f)] public float fog;
        [Tooltip("Added to the exposure, saturation and temperature of the hour.")]
        [Range(-1f, 1f)] public float exposureEv;
        [Range(-50f, 50f)] public float saturation;
        [Range(-50f, 50f)] public float temperature;

        public static WeatherLook Clear => new WeatherLook { sky = 1f, sun = 1f, shadow = 1f, ambient = 1f, fog = 1f };

        public static WeatherLook Lerp(in WeatherLook a, in WeatherLook b, float t) => new WeatherLook
        {
            overcast = Mathf.Lerp(a.overcast, b.overcast, t),
            sky = Mathf.Lerp(a.sky, b.sky, t),
            sun = Mathf.Lerp(a.sun, b.sun, t),
            shadow = Mathf.Lerp(a.shadow, b.shadow, t),
            ambient = Mathf.Lerp(a.ambient, b.ambient, t),
            cloudCover = Mathf.Lerp(a.cloudCover, b.cloudCover, t),
            fog = Mathf.Lerp(a.fog, b.fog, t),
            exposureEv = Mathf.Lerp(a.exposureEv, b.exposureEv, t),
            saturation = Mathf.Lerp(a.saturation, b.saturation, t),
            temperature = Mathf.Lerp(a.temperature, b.temperature, t)
        };

        /// <summary>The hour's light under this weather.</summary>
        public LookKey Over(LookKey key, Color grey)
        {
            float cover = overcast;
            Color Cloudy(Color c, float amount, float brightness = 1f)
            {
                Color flat = grey * (c.grayscale * brightness);
                flat.a = c.a;
                return Color.Lerp(c, flat, cover * amount);
            }
            key.sunIntensity *= sun;
            key.sunColor = Cloudy(key.sunColor, 0.8f);
            key.shadowStrength *= shadow;
            key.ambientSky = Cloudy(key.ambientSky, 0.7f) * ambient;
            key.ambientEquator = Cloudy(key.ambientEquator, 0.7f) * ambient;
            key.ambientGround *= ambient;
            key.skyBrightness *= sky;
            key.skyTop = Cloudy(key.skyTop, 1f, 1.1f);
            key.skyHorizon = Cloudy(key.skyHorizon, 0.95f, 0.92f);
            key.cloudColor = Cloudy(key.cloudColor, 1f, 0.78f);
            key.fogColor = Cloudy(key.fogColor, 0.95f, 0.92f);
            // The hills lie behind the haze, or the fogged meadow in front of them shows as a pale band.
            key.hillColor = Color.Lerp(Cloudy(key.hillColor, 0.6f, 0.9f), key.fogColor, fog > 1f ? 1.1f * (1f - 1f / fog) : 0f);
            key.sunGlow *= 1f - 0.97f * cover;
            key.cloudCover = Mathf.Clamp01(key.cloudCover + cloudCover);
            key.fogDensity *= fog;
            key.exposureEv += exposureEv;
            key.saturation += saturation;
            key.temperature += temperature;
            return key;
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

        [Header("Weather, over the light of the hour (M.10d)")]
        public Color overcastGrey = new Color(0.95f, 1f, 1.05f);
        public WeatherLook cloudy = new WeatherLook
        {
            overcast = 0.75f, sky = 0.8f, sun = 0.5f, shadow = 0.6f, ambient = 1f, cloudCover = 0.4f, fog = 1.5f,
            saturation = -5f, temperature = -3f
        };
        public WeatherLook hot = new WeatherLook
        {
            sky = 1.08f, sun = 1.15f, shadow = 1f, ambient = 1f, cloudCover = -0.4f, fog = 1.9f,
            exposureEv = 0.12f, saturation = -3f, temperature = 11f
        };
        public WeatherLook rain = new WeatherLook
        {
            overcast = 1f, sky = 0.62f, sun = 0.22f, shadow = 0.3f, ambient = 0.9f, cloudCover = 0.6f, fog = 3f,
            saturation = -7f, temperature = -3f
        };
        [Tooltip("Share of the day the turf stays shiny after the rain has stopped.")]
        [Range(0.01f, 1f)] public float dryingTime01 = 0.3f;

        public WeatherLook Weather(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Cloudy: return cloudy;
                case WeatherKind.Hot: return hot;
                case WeatherKind.Rain: return rain;
                default: return WeatherLook.Clear;
            }
        }

        /// <summary>Rain falling at this time of day, 0-1; the same window the moisture follows.</summary>
        public static float RainAt(float time01, in WeatherSettings w)
        {
            const float edge = 0.025f;
            if (w.rainPerDay <= 0f)
            {
                return 0f;
            }
            float begun = w.rainStart01 <= 0f ? 1f : Mathf.InverseLerp(w.rainStart01, w.rainStart01 + edge, time01);
            return Mathf.Min(begun, Mathf.InverseLerp(w.rainEnd01, w.rainEnd01 - edge, time01));
        }

        /// <summary>Film of rain on the turf, 0-1: full while it rains, then drying.</summary>
        public float FilmAt(float time01, in WeatherSettings w)
        {
            float rainNow = RainAt(time01, w);
            return w.rainPerDay <= 0f || time01 < w.rainEnd01
                ? rainNow
                : Mathf.Max(rainNow, 1f - (time01 - w.rainEnd01) / dryingTime01);
        }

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
