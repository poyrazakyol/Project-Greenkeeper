using System;
using Greenkeeper.Core;
using Greenkeeper.Pitch;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>One kind of weather: how often it comes and what it does (GDD §3.2.4).</summary>
    [Serializable]
    public struct WeatherSettings
    {
        [Tooltip("Relative frequency on days that may have it.")]
        [Min(0f)] public float weight;
        [Tooltip("Moisture units (0-100) a sunlit cell loses over the day.")]
        [Min(0f)] public float evaporationPerDay;
        [Tooltip("Part of the evaporation that turf in all-day shade is spared.")]
        [Range(0f, 1f)] public float shadeRelief;
        [Tooltip("Moisture units rain adds over the day.")]
        [Min(0f)] public float rainPerDay;
        [Tooltip("Extra water collecting in the deepest low spots.")]
        [Min(0f)] public float lowSpotRain;
        [Range(0f, 1f)] public float rainStart01;
        [Range(0f, 1f)] public float rainEnd01;
        [Tooltip("Wet clippings fill the basket faster.")]
        [Min(0.1f)] public float clippingsMultiplier;

        public DayMoistureParams ToMoisture() => new DayMoistureParams
        {
            EvaporationPerDay = evaporationPerDay,
            ShadeRelief = shadeRelief,
            RainPerDay = rainPerDay,
            LowSpotRain = lowSpotRain,
            RainStart01 = rainStart01,
            RainEnd01 = rainEnd01
        };
    }

    /// <summary>
    /// Weather data (M.10d). Rules of the draw live in DayPlanGenerator; the
    /// look of each weather belongs to the look profile, not here.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Weather Profile", fileName = "Weather_New")]
    public sealed class WeatherProfileSO : ScriptableObject
    {
        [Tooltip("First days of a career without hard weather or events.")]
        [Min(0)] public int calmDays = 2;
        [Tooltip("Days after the calm ones by which the first difficulty (hot, rain or event) has come for certain; 0 = left to chance.")]
        [Min(0)] public int firstDifficultyWithinDays = 2;
        [Tooltip("Share of rain when that first difficulty has to be forced. Low: rain is free water, and watering should matter before the second match.")]
        [Range(0f, 1f)] public float firstRainShare = 0.15f;
        [Tooltip("The same difficulty comes at most this many days in a row.")]
        [Range(1, 2)] public int maxSameDifficultyInARow = 2;

        public WeatherSettings clear = new WeatherSettings
        {
            weight = 0.32f, evaporationPerDay = 14f, shadeRelief = 0.35f, clippingsMultiplier = 1f
        };
        public WeatherSettings cloudy = new WeatherSettings
        {
            weight = 0.32f, evaporationPerDay = 9f, shadeRelief = 0.1f, clippingsMultiplier = 1f
        };
        public WeatherSettings hot = new WeatherSettings
        {
            weight = 0.18f, evaporationPerDay = 25f, shadeRelief = 0.5f, clippingsMultiplier = 1f
        };
        public WeatherSettings rain = new WeatherSettings
        {
            weight = 0.18f, evaporationPerDay = 0f, rainPerDay = 30f, lowSpotRain = 40f, rainEnd01 = 0.7f,
            clippingsMultiplier = 1.4f
        };

        [Header("Low spots (fixed per stadium)")]
        [Min(0)] public int lowSpotCount = 6;
        [Min(0.5f)] public float lowSpotRadiusMinM = 2.5f;
        [Min(0.5f)] public float lowSpotRadiusMaxM = 4.5f;

        public WeatherSettings Get(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Cloudy: return cloudy;
                case WeatherKind.Hot: return hot;
                case WeatherKind.Rain: return rain;
                default: return clear;
            }
        }
    }
}
