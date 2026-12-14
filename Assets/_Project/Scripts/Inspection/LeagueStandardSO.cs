using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// League strictness for one career tier (TDD §5.3, GDD §1.5). One asset
    /// per tier; M.4 ships Tier 1 (amateur) and Tier 2 (3rd league). Height
    /// band, tolerance and line deviation come from the TDD/GDD table; the
    /// remaining fields are M.4 calibration (InspectionCalibrationTests pins
    /// the scenarios they must satisfy). Field defaults are the Tier 1 values.
    ///
    /// 📌 M.4 deviation: league strictness comes from tolerances on the whole
    /// in-pitch grid, not from a seeded sample count (TDD §6.2), and the item
    /// weights / score curves live here instead of on InspectionItemSO.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/League Standard", fileName = "League_New")]
    public sealed class LeagueStandardSO : ScriptableObject
    {
        public string leagueName = "Amatör Lig";
        [Range(1, 5)] public int tier = 1;

        [Header("Grass height (TDD §5.3 table)")]
        public float grassHeightMinMm = 25f;
        public float grassHeightMaxMm = 50f;
        [Tooltip("Inspector tolerance: distance outside the band at which a cell scores 0 (linear).")]
        public float grassHeightToleranceMm = 10f;
        [Tooltip("Height standard deviation at/below which uniformity is full.")]
        public float heightUniformityFullStdDevMm = 1.5f;
        [Tooltip("Height standard deviation at/above which uniformity is 0.")]
        public float heightUniformityZeroStdDevMm = 3f;
        [Tooltip("Share of the band term inside the height item; the rest is uniformity.")]
        [Range(0f, 1f)] public float heightBandWeight = 0.6f;

        [Header("Lines")]
        [Tooltip("Average deviation (cm) at/below which smoothness is full (TDD §5.3 table).")]
        public float lineDeviationMaxCm = 5f;
        [Tooltip("Smoothness reaches 0 at lineDeviationMaxCm × this.")]
        public float lineDeviationZeroMultiplier = 4f;
        [Tooltip("Overall coverage ratio that earns full completeness credit.")]
        [Range(0.05f, 1f)] public float lineCoverageFullCredit = 0.85f;
        [Tooltip("Mean PaintCoverage (0-100) under the painted ideal that counts as fully fresh.")]
        [Range(1f, 100f)] public float lineFreshPaintFullCredit = 60f;

        [Header("Moisture (target range)")]
        [Range(0f, 100f)] public float moistureTargetMin = 30f;
        [Range(0f, 100f)] public float moistureTargetMax = 85f;
        [Tooltip("Distance outside the range at which a cell scores 0 (linear).")]
        public float moistureTolerance = 15f;

        [Header("Damage")]
        [Tooltip("A cell counts as damaged when Damage > this.")]
        [Range(0, 100)] public int damageCellThreshold = 40;
        [Tooltip("Damaged-cell ratio (in-pitch) at which the item scores 0.")]
        [Range(0.001f, 1f)] public float damagedRatioForZero = 0.15f;

        [Header("Weights (normalized)")]
        public float weightGrassHeight = 0.35f;
        public float weightLines = 0.35f;
        public float weightMoisture = 0.15f;
        public float weightDamage = 0.15f;

        [Header("Grade thresholds (minimum total)")]
        public float gradeAPlus = 95f;
        public float gradeA = 88f;
        public float gradeB = 75f;
        public float gradeC = 60f;
        public float gradeD = 45f;

        public InspectionStandard ToStandard()
        {
            return new InspectionStandard
            {
                HeightMinMm = grassHeightMinMm,
                HeightMaxMm = grassHeightMaxMm,
                HeightToleranceMm = grassHeightToleranceMm,
                UniformityFullStdDevMm = heightUniformityFullStdDevMm,
                UniformityZeroStdDevMm = heightUniformityZeroStdDevMm,
                HeightBandWeight = heightBandWeight,
                LineDeviationMaxCm = lineDeviationMaxCm,
                LineDeviationZeroCm = lineDeviationMaxCm * lineDeviationZeroMultiplier,
                LineCoverageFullCredit = lineCoverageFullCredit,
                LineFreshPaintFullCredit = lineFreshPaintFullCredit,
                MoistureMin = moistureTargetMin,
                MoistureMax = moistureTargetMax,
                MoistureTolerance = moistureTolerance,
                DamageCellThreshold = damageCellThreshold,
                DamagedRatioForZero = damagedRatioForZero,
                WeightGrassHeight = weightGrassHeight,
                WeightLines = weightLines,
                WeightMoisture = weightMoisture,
                WeightDamage = weightDamage,
                GradeAPlus = gradeAPlus,
                GradeA = gradeA,
                GradeB = gradeB,
                GradeC = gradeC,
                GradeD = gradeD
            };
        }

        private void OnValidate()
        {
            grassHeightMaxMm = Mathf.Max(grassHeightMinMm, grassHeightMaxMm);
            grassHeightToleranceMm = Mathf.Max(0.1f, grassHeightToleranceMm);
            heightUniformityFullStdDevMm = Mathf.Max(0f, heightUniformityFullStdDevMm);
            heightUniformityZeroStdDevMm = Mathf.Max(heightUniformityFullStdDevMm + 0.1f, heightUniformityZeroStdDevMm);
            lineDeviationMaxCm = Mathf.Max(0.1f, lineDeviationMaxCm);
            lineDeviationZeroMultiplier = Mathf.Max(1.1f, lineDeviationZeroMultiplier);
            moistureTargetMax = Mathf.Max(moistureTargetMin, moistureTargetMax);
            moistureTolerance = Mathf.Max(0.1f, moistureTolerance);
            weightGrassHeight = Mathf.Max(0f, weightGrassHeight);
            weightLines = Mathf.Max(0f, weightLines);
            weightMoisture = Mathf.Max(0f, weightMoisture);
            weightDamage = Mathf.Max(0f, weightDamage);
        }
    }
}
