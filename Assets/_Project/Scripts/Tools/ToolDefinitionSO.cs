using UnityEngine;

namespace Greenkeeper.Tools
{
    /// <summary>
    /// Tool stats (TDD §5.3, Phase 0 family). New equipment = new asset, code
    /// unchanged: higher-tier mowers reuse MowerTool behavior with different
    /// stats. The one-third rule's values live here by decision (F0.5 plan): they sit
    /// in the tool design space (blade quality) and TDD §5.3 defines no
    /// separate turf-rules SO family.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Tool Definition", fileName = "Tool_New")]
    public sealed class ToolDefinitionSO : ScriptableObject
    {
        [Header("Identity")]
        public string toolName = "Push Mower";

        [Header("Visual")]
        [Tooltip("Model prefab (TDD §5.3). Its root is the cut anchor: placed mowForwardOffsetM ahead of the player; the art offset lives inside the prefab. Empty = primitive placeholder.")]
        public GameObject modelPrefab;

        [Header("Mowing")]
        [Tooltip("Cut swath width in meters (capsule sweep diameter).")]
        public float mowWidthM = 0.5f;
        [Tooltip("Extra radius of the GPU stamps only (m). Neighbouring passes overlap in the picture, so no faint seam stays between them; the cut itself (CPU grid) is not affected.")]
        [Min(0f)] public float visualStampRimM = 0.06f;
        [Tooltip("Cut center distance in front of the player (push mower deck offset).")]
        public float mowForwardOffsetM = 0.7f;
        [Tooltip("Cut height steps in mm. Includes heights that stress long grass on purpose — wrong settings must be reachable (GDD §3.1.1).")]
        public float[] cutHeightStepsMm = { 10f, 15f, 20f, 25f, 30f, 35f, 40f, 45f };
        [Tooltip("Must be safe on the tallest starting grass (one-third rule): 40 mm for 58 mm blades.")]
        public int defaultStepIndex = 6; // 40 mm

        [Header("Basket")]
        public float basketCapacityL = 50f;
        [Tooltip("Clippings volume produced per m² per mm of cut grass.")]
        public float clippingsLPerM2PerMm = 0.35f;
        [Tooltip("Seconds the empty interaction must be held (tempo-break micro task).")]
        public float basketEmptySeconds = 2f;

        [Header("Fuel (GDD §3.2.7, M.10d)")]
        [Tooltip("Seconds of cutting on a full tank. 0 = no fuel system.")]
        [Min(0f)] public float fuelSeconds = 200f;
        [Tooltip("Seconds the refuel key is held at the shed.")]
        [Min(0.1f)] public float refuelSeconds = 2f;

        [Header("One-third rule (GDD §3.1.1 / TDD §4.2, M.10d)")]
        [Tooltip("Share of the tallest blade the HUD still calls safe.")]
        [Range(0.05f, 0.95f)] public float safeCutFraction = 1f / 3f;
        [Tooltip("Share of the blade from which a cell is stressed. Looser than the safe share: a player who follows the HUD never pays.")]
        [Range(0.05f, 0.95f)] public float stressCutFraction = 0.38f;
        [Tooltip("Share at which the health loss is full.")]
        [Range(0.05f, 1f)] public float stressFullFraction = 0.6f;
        [Range(0, 100)] public int stressMinHealthLoss = 12;
        [Range(0, 100)] public int stressMaxHealthLoss = 35;
        [Tooltip("Cutting alone never takes health below this; with the nightly recovery the turf is back in 1-2 nights.")]
        [Range(0, 100)] public int stressHealthFloor = 35;
        [Tooltip("Radius (m) around the deck and the aim point the safe limit looks at.")]
        [Min(0.5f)] public float safeCutScanRadiusM = 2.5f;

        [Header("Progress")]
        [Tooltip("Height band tolerance for the completion counter (± mm). Superseded by LeagueStandardSO at MVP (M.4).")]
        public float progressToleranceMm = 2f;

        [Header("Audio (empty = procedural placeholder is synthesized, F0.7)")]
        public AudioClip engineLoopClip;
        public AudioClip cuttingLoopClip;
        public AudioClip basketFullClip;
        [Tooltip("Cut throughput (summed mm across cells per second) treated as full-volume cutting.")]
        public float cutRateFullScaleMmPerSec = 100f;

        [Header("Movement (M.5b upgrades)")]
        [Tooltip("Walk/sprint speed multiplier while this tool is equipped (1 = base). Pro equipment pushes easier.")]
        public float moveSpeedMultiplier = 1f;

        [Header("Progression (M.5b shop: price in ₺, tier that unlocks it)")]
        public int unlockTier = 1;
        public float price = 0f;

        public CutStressParams ToCutStress()
        {
            return new CutStressParams
            {
                SafeFraction = safeCutFraction,
                StressFraction = stressCutFraction,
                FullFraction = stressFullFraction,
                MinHealthLoss = stressMinHealthLoss,
                MaxHealthLoss = stressMaxHealthLoss,
                HealthFloor = stressHealthFloor
            };
        }
    }
}
