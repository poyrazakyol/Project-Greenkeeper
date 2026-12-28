using UnityEngine;

namespace Greenkeeper.Pitch
{
    /// <summary>
    /// Growth curve parameters (TDD §5.3, MVP family). Decision (M.1 plan):
    /// the overnight moisture and paint fade rates also live here — the whole
    /// night process tunes from one asset; TDD defines no separate day-end SO
    /// family. The season multiplier is flat until the M.5 calendar drives it.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Grass Growth Profile", fileName = "GrassGrowth_New")]
    public sealed class GrassGrowthProfileSO : ScriptableObject
    {
        [Header("Growth")]
        public float baseGrowthMmPerDay = 1.4f;
        [Tooltip("Flat until the M.5 season calendar drives it.")]
        public float seasonMultiplier = 1f;
        [Tooltip("Optimal moisture band (0-100): full growth inside, linear falloff outside.")]
        public float moistureLowOpt = 40f;
        public float moistureHighOpt = 75f;
        public float maxGrassHeightMm = 60f;
        [Range(0f, 0.5f)] public float growthJitterFraction = 0.25f;

        [Header("Overnight moisture")]
        [Range(0f, 100f)] public float overnightMoistureTarget = 50f;
        [Range(0f, 1f)] public float overnightMoistureLerp = 0.6f;
        [Tooltip("Cells whose DAY-END moisture (before overnight dew) is below this count as dried on the morning card. Genuinely dry, not mid-range.")]
        [Range(0f, 100f)] public float driedMoistureThreshold = 18f;

        [Header("Paint fade")]
        [Tooltip("PaintCoverage units (0-100) lost per night. The liner writes paint from M.2 on.")]
        public float paintFadePerDay = 6f;

        [Header("Nightly recovery (M.10d)")]
        [Tooltip("Health a stressed cell gains per night, up to the target. 0 = off.")]
        [Range(0, 100)] public int healthRecoveryPerNight = 18;
        [Range(0, 100)] public int healthRecoveryTarget = 70;
        [Tooltip("Light wear (damage below erosionMinDamage) that grows out per night. Divots wait for the fork.")]
        [Range(0, 30)] public int wearRecoveryPerNight = 4;

        [Header("Regrowth after repair (M.6)")]
        [Tooltip("Growth multiplier for cells reseeded by the divot fork while their RegrowthNights counter runs.")]
        public float regrowthGrowthMultiplier = 4f;

        [Header("Neglect erosion (M.6)")]
        [Tooltip("Cells at or above this damage are unrepaired damage: they lose health and grow overnight.")]
        [Range(1, 100)] public int erosionMinDamage = 30;
        [Tooltip("Damage an eroding cell gains per night.")]
        public float erosionDamagePerNight = 2f;
        [Tooltip("Fraction of an eroding cell's damage pushed into each 4-neighbour per night (spots widen).")]
        [Range(0f, 0.5f)] public float erosionSpreadFraction = 0.08f;
        [Tooltip("Per-cell seeded variation of the spread (± this fraction).")]
        [Range(0f, 1f)] public float erosionSpreadJitter = 0.5f;
        [Tooltip("Health lost per night by a cell at damage 100 (scales linearly with damage).")]
        public float erosionHealthLossAtFullDamage = 6f;

        public DayEndParams ToParams()
        {
            return new DayEndParams
            {
                BaseGrowthMmPerDay = baseGrowthMmPerDay,
                SeasonMultiplier = seasonMultiplier,
                MoistureLowOpt = moistureLowOpt,
                MoistureHighOpt = moistureHighOpt,
                MaxGrassHeightMm = maxGrassHeightMm,
                GrowthJitterFraction = growthJitterFraction,
                OvernightMoistureTarget = overnightMoistureTarget,
                OvernightMoistureLerp = overnightMoistureLerp,
                DriedMoistureThreshold = driedMoistureThreshold,
                PaintFadePerDay = paintFadePerDay,
                RegrowthGrowthMultiplier = regrowthGrowthMultiplier,
                HealthRecoveryPerNight = healthRecoveryPerNight,
                HealthRecoveryTarget = healthRecoveryTarget,
                WearRecoveryPerNight = wearRecoveryPerNight,
                // Damage that erodes does not heal by itself.
                HealthRecoveryDamageLimit = erosionMinDamage
            };
        }

        public ErosionParams ToErosionParams()
        {
            return new ErosionParams
            {
                MinDamage = erosionMinDamage,
                DamagePerNight = erosionDamagePerNight,
                SpreadFraction = erosionSpreadFraction,
                SpreadJitter = erosionSpreadJitter,
                HealthLossAtFullDamage = erosionHealthLossAtFullDamage
            };
        }

        private void OnValidate()
        {
            moistureHighOpt = Mathf.Max(moistureHighOpt, moistureLowOpt);
            maxGrassHeightMm = Mathf.Clamp(maxGrassHeightMm, 1f, 60f);
            baseGrowthMmPerDay = Mathf.Max(0f, baseGrowthMmPerDay);
            paintFadePerDay = Mathf.Max(0f, paintFadePerDay);
            regrowthGrowthMultiplier = Mathf.Max(1f, regrowthGrowthMultiplier);
            erosionDamagePerNight = Mathf.Max(0f, erosionDamagePerNight);
            erosionHealthLossAtFullDamage = Mathf.Max(0f, erosionHealthLossAtFullDamage);
        }
    }
}
