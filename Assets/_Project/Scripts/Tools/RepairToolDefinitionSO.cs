using UnityEngine;

namespace Greenkeeper.Tools
{
    /// <summary>
    /// Divot fork stats (TDD §4.5, M.6). Dedicated SO (per-tool decision, like
    /// the liner and hose): repair stats share nothing with the other tools.
    /// Time is the only cost — no money, no shop entry (M.6 scope).
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Repair Tool Definition", fileName = "RepairTool_New")]
    public sealed class RepairToolDefinitionSO : ScriptableObject
    {
        public string toolName = "Divot Fork";

        [Header("Aim")]
        [Tooltip("Max distance along the view ray to the ground point the fork can reach.")]
        public float maxRangeM = 3.5f;
        [Tooltip("Radius of the repaired ground disc around the aim point, in metres.")]
        public float repairRadiusM = 0.7f;

        [Header("Repair")]
        [Tooltip("Damage units (0-100) removed per second from every cell in the disc while held.")]
        public float repairRatePerSec = 90f;
        [Tooltip("A cell whose damage is above this when the fork touches it was bald (blades culled): its turf is re-laid short.")]
        [Range(0, 100)] public int reseedAboveDamage = 50;
        [Tooltip("Grass height (mm) of re-laid turf — new grass, short and light green.")]
        [Range(0f, 60f)] public float regrowHeightMm = 15f;
        [Tooltip("Nights of boosted regrowth for re-laid turf (GrassGrowthProfileSO.regrowthGrowthMultiplier).")]
        [Range(0, 255)] public int regrowthNights = 4;
        [Tooltip("When repair brings a cell to damage 0 its health is lifted to at least this (stadium start value 70): neglect's scar heals with the repair.")]
        [Range(0, 100)] public int healthFloorOnRepair = 70;

        [Header("Feel (empty clips = procedural placeholders)")]
        public AudioClip pokeClip;
        public AudioClip completeClip;

        [Header("Movement / visual")]
        [Tooltip("Walk/sprint speed multiplier while the fork is equipped (1 = base).")]
        public float moveSpeedMultiplier = 1f;
        [Tooltip("Fork model prefab. Empty = primitive placeholder (ASSET_LIST #7 pending).")]
        public GameObject modelPrefab;

        [Header("Progression (not sold in the shop at M.6)")]
        public int unlockTier = 1;
        public float price = 0f;

        public RepairParams ToParams()
        {
            return new RepairParams
            {
                ReseedAboveDamage = reseedAboveDamage,
                RegrowHeightMm = regrowHeightMm,
                RegrowthNights = (byte)Mathf.Clamp(regrowthNights, 0, 255),
                HealthFloorOnRepair = (byte)Mathf.Clamp(healthFloorOnRepair, 0, 100)
            };
        }

        private void OnValidate()
        {
            maxRangeM = Mathf.Max(0.1f, maxRangeM);
            repairRadiusM = Mathf.Max(0.05f, repairRadiusM);
            repairRatePerSec = Mathf.Max(0f, repairRatePerSec);
        }
    }
}
