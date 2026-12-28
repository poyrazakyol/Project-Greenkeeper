using Unity.Mathematics;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Plain parameters of the match damage model (M.5a). Built from
    /// MatchDamageProfileSO.ToParams() so the pure generator and its tests
    /// never touch ScriptableObjects (CLAUDE.md rules 4–5).
    /// </summary>
    public struct MatchDamageParams
    {
        // Pitch (world metres, centred on the origin; X = length, Z = width).
        public float PitchLengthM;
        public float PitchWidthM;

        // Zone density field (TDD §7: goal areas 1.0, central corridor 0.8,
        // wings 0.5, corners 0.3). Each zone is a Gaussian bump; the field
        // is the max of the bumps and a low background.
        public float GoalMouthDensity;
        /// <summary>Distance of the goal-mouth peak from the goal line (m).</summary>
        public float GoalMouthDepthM;
        public float GoalMouthSigmaDepthM;
        public float GoalMouthSigmaWidthM;
        public float CorridorDensity;
        public float CorridorSigmaM;
        public float WingDensity;
        /// <summary>Distance of the wing lane from the touchline (m).</summary>
        public float WingInsetM;
        public float WingSigmaM;
        /// <summary>Wings fade out over this distance before each goal line (corners stay light).</summary>
        public float WingEndFadeM;
        public float CornerDensity;
        public float CornerSigmaM;
        public float BackgroundDensity;
        /// <summary>&gt; 0: the same density everywhere instead of the lanes (youth training, M.10d).</summary>
        public float EvenDensity;

        // Match strength.
        public float Intensity;

        // Wear: low/medium damage over the whole pitch (scuffing, mud tint).
        /// <summary>Damage added at density 1 and condition 1 (0–100 scale).</summary>
        public float WearMax;
        /// <summary>Per-cell multiplicative jitter amplitude (0.25 = ±25 %).</summary>
        public float WearJitter;

        // Divots: seeded Poisson-disk (dart throwing) points.
        public int DivotAttempts;
        public float DivotRadiusM;
        public float DivotMinSpacingM;
        public int DivotDamageMin;
        public int DivotDamageMax;

        // Conditions at kick-off (GDD §3.2.1: wet ground and long grass tear more).
        /// <summary>Moisture where the wet boost starts (0–100).</summary>
        public float WetStart;
        /// <summary>Moisture where the wet boost reaches WetMaxMultiplier.</summary>
        public float WetFull;
        public float WetMaxMultiplier;
        public float LongGrassStartMm;
        public float LongGrassFullMm;
        public float LongGrassMaxMultiplier;

        /// <summary>Damage above which blades are culled (GrassBlade _DamageThreshold 0.5 ⇒ 50). Report statistic only.</summary>
        public int BaldThreshold;
    }

    /// <summary>
    /// Analytic zone density over the pitch (M.5a). 📌 TDD §3.1/§7 foresee a
    /// per-cell ZoneId tag; the density is computed from the cell position
    /// instead, so the grid initializer and the save format stay unchanged
    /// and tuning the profile never invalidates stored grids.
    /// </summary>
    public static class MatchDamageZones
    {
        /// <summary>Density in [0,1] at world (x, z); the pitch is centred on the origin.</summary>
        public static float Density(float x, float z, in MatchDamageParams p)
        {
            if (p.EvenDensity > 0f)
            {
                return math.saturate(p.EvenDensity);
            }
            float halfLength = p.PitchLengthM * 0.5f;
            float halfWidth = p.PitchWidthM * 0.5f;
            float toGoalLine = halfLength - math.abs(x);   // 0 at the goal line
            float toTouchline = halfWidth - math.abs(z);   // 0 at the touchline

            float goal = p.GoalMouthDensity
                * Gauss(toGoalLine - p.GoalMouthDepthM, p.GoalMouthSigmaDepthM)
                * Gauss(z, p.GoalMouthSigmaWidthM);
            float corridor = p.CorridorDensity * Gauss(z, p.CorridorSigmaM);
            float endFade = p.WingEndFadeM > 0f ? math.saturate(toGoalLine / p.WingEndFadeM) : 1f;
            float wing = p.WingDensity * Gauss(toTouchline - p.WingInsetM, p.WingSigmaM) * endFade;
            float corner = p.CornerDensity
                * Gauss(math.length(new float2(toGoalLine, toTouchline)), p.CornerSigmaM);

            float d = math.max(p.BackgroundDensity, math.max(goal, math.max(corridor, math.max(wing, corner))));
            return math.saturate(d);
        }

        /// <summary>Kick-off condition multiplier of one cell (≥ 1): wet ground × long grass.</summary>
        public static float WetMultiplier(float moisture, in MatchDamageParams p) =>
            1f + (p.WetMaxMultiplier - 1f) * Ramp(moisture, p.WetStart, p.WetFull);

        public static float LongGrassMultiplier(float heightMm, in MatchDamageParams p) =>
            1f + (p.LongGrassMaxMultiplier - 1f) * Ramp(heightMm, p.LongGrassStartMm, p.LongGrassFullMm);

        private static float Gauss(float d, float sigma) =>
            sigma > 0f ? math.exp(-(d * d) / (2f * sigma * sigma)) : (d == 0f ? 1f : 0f);

        private static float Ramp(float value, float start, float full) =>
            full > start ? math.saturate((value - start) / (full - start)) : (value >= start ? 1f : 0f);
    }
}
