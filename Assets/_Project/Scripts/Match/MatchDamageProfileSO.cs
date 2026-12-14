using Greenkeeper.Pitch;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Match damage data (TDD §5.3 MatchDamageProfileSO, §7). Zone densities
    /// follow TDD §7 (goal areas 1.0, central corridor 0.8, wings 0.5,
    /// corners 0.3). Weather multipliers are Phase 2 — wet ground here is the
    /// player's own watering, read per cell at kick-off.
    /// Calibration is pinned by MatchDamageCalibrationTests.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Match Damage Profile", fileName = "MatchDamage_Default")]
    public sealed class MatchDamageProfileSO : ScriptableObject
    {
        [Header("Zones (density 0–1, sizes in metres)")]
        [Range(0f, 1f)] public float goalMouthDensity = 1f;
        [Tooltip("Distance of the goal-mouth peak from the goal line.")]
        public float goalMouthDepthM = 6f;
        public float goalMouthSigmaDepthM = 5f;
        public float goalMouthSigmaWidthM = 7f;
        [Range(0f, 1f)] public float corridorDensity = 0.8f;
        public float corridorSigmaM = 9f;
        [Range(0f, 1f)] public float wingDensity = 0.5f;
        [Tooltip("Distance of the wing lane from the touchline.")]
        public float wingInsetM = 5f;
        public float wingSigmaM = 4f;
        [Tooltip("Wings fade out over this distance before each goal line, so corners stay light.")]
        public float wingEndFadeM = 12f;
        [Range(0f, 1f)] public float cornerDensity = 0.3f;
        public float cornerSigmaM = 4f;
        [Range(0f, 1f)] public float backgroundDensity = 0.2f;

        [Header("Match")]
        [Tooltip("Overall match strength (scales wear and divot attempts).")]
        public float intensity = 1f;

        [Header("Wear (whole pitch, mud tint)")]
        [Tooltip("Damage added at density 1 and condition 1 (0–100).")]
        public float wearMax = 22f;
        [Range(0f, 1f)] public float wearJitter = 0.25f;

        [Header("Divots (seeded Poisson disk)")]
        public int divotAttempts = 1100;
        public float divotRadiusM = 0.6f;
        public float divotMinSpacingM = 1.5f;
        [Range(0, 100)] public int divotDamageMin = 60;
        [Range(0, 100)] public int divotDamageMax = 90;

        [Header("Kick-off conditions")]
        [Range(0f, 100f)] public float wetStart = 65f;
        [Range(0f, 100f)] public float wetFull = 90f;
        public float wetMaxMultiplier = 1.6f;
        public float longGrassStartMm = 35f;
        public float longGrassFullMm = 55f;
        public float longGrassMaxMultiplier = 1.4f;

        [Header("Statistics")]
        [Tooltip("Damage above which blades are culled (GrassBlade _DamageThreshold 0.5).")]
        [Range(0, 100)] public int baldThreshold = 50;

        public MatchDamageParams ToParams(StadiumDefinitionSO stadium)
        {
            return new MatchDamageParams
            {
                PitchLengthM = stadium.pitchLengthM,
                PitchWidthM = stadium.pitchWidthM,
                GoalMouthDensity = goalMouthDensity,
                GoalMouthDepthM = goalMouthDepthM,
                GoalMouthSigmaDepthM = goalMouthSigmaDepthM,
                GoalMouthSigmaWidthM = goalMouthSigmaWidthM,
                CorridorDensity = corridorDensity,
                CorridorSigmaM = corridorSigmaM,
                WingDensity = wingDensity,
                WingInsetM = wingInsetM,
                WingSigmaM = wingSigmaM,
                WingEndFadeM = wingEndFadeM,
                CornerDensity = cornerDensity,
                CornerSigmaM = cornerSigmaM,
                BackgroundDensity = backgroundDensity,
                Intensity = intensity,
                WearMax = wearMax,
                WearJitter = wearJitter,
                DivotAttempts = divotAttempts,
                DivotRadiusM = divotRadiusM,
                DivotMinSpacingM = divotMinSpacingM,
                DivotDamageMin = divotDamageMin,
                DivotDamageMax = divotDamageMax,
                WetStart = wetStart,
                WetFull = wetFull,
                WetMaxMultiplier = wetMaxMultiplier,
                LongGrassStartMm = longGrassStartMm,
                LongGrassFullMm = longGrassFullMm,
                LongGrassMaxMultiplier = longGrassMaxMultiplier,
                BaldThreshold = baldThreshold
            };
        }
    }
}
