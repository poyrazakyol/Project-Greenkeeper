using Greenkeeper.Core;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Plain-data league strictness the pure inspection reads (produced by
    /// LeagueStandardSO.ToStandard, constructed directly in tests). All
    /// targets, tolerances, weights and grade thresholds of the report card
    /// live here — nothing is hard-coded in the scorers (CLAUDE.md rule 4).
    /// </summary>
    public struct InspectionStandard
    {
        // --- Grass height (whole in-pitch grid) ---
        public float HeightMinMm;
        public float HeightMaxMm;
        /// <summary>Distance outside the band at which a cell scores 0 (linear falloff).</summary>
        public float HeightToleranceMm;
        /// <summary>Height standard deviation at/below which uniformity is full.</summary>
        public float UniformityFullStdDevMm;
        /// <summary>Height standard deviation at/above which uniformity is 0.</summary>
        public float UniformityZeroStdDevMm;
        /// <summary>Share of the band term inside the height item (rest is uniformity), 0–1.</summary>
        public float HeightBandWeight;

        // --- Lines (stroke score × paint freshness) ---
        /// <summary>Average deviation at/below which smoothness is full (TDD §5.3 lineDeviationMaxCm).</summary>
        public float LineDeviationMaxCm;
        /// <summary>Average deviation at/above which smoothness is 0.</summary>
        public float LineDeviationZeroCm;
        /// <summary>Overall coverage ratio that earns full completeness credit.</summary>
        public float LineCoverageFullCredit;
        /// <summary>Mean PaintCoverage (0–100) under the painted ideal that counts as fully fresh.</summary>
        public float LineFreshPaintFullCredit;

        // --- Moisture (whole in-pitch grid) ---
        public float MoistureMin;
        public float MoistureMax;
        /// <summary>Distance outside the target range at which a cell scores 0.</summary>
        public float MoistureTolerance;

        // --- Damage ---
        /// <summary>A cell counts as damaged when Damage &gt; this.</summary>
        public int DamageCellThreshold;
        /// <summary>Damaged-cell ratio at which the item scores 0.</summary>
        public float DamagedRatioForZero;

        // --- Weights (normalized at combine time) ---
        public float WeightGrassHeight;
        public float WeightLines;
        public float WeightMoisture;
        public float WeightDamage;

        // --- Grade thresholds (minimum score for each grade; below D is F) ---
        public float GradeAPlus;
        public float GradeA;
        public float GradeB;
        public float GradeC;
        public float GradeD;

        public float Weight(InspectionItemKind kind)
        {
            switch (kind)
            {
                case InspectionItemKind.GrassHeight: return WeightGrassHeight;
                case InspectionItemKind.Lines: return WeightLines;
                case InspectionItemKind.Moisture: return WeightMoisture;
                default: return WeightDamage;
            }
        }
    }
}
