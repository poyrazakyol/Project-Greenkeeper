using UnityEngine;

namespace Greenkeeper.Tools
{
    /// <summary>
    /// Line-marker stats (TDD §4.3, §5.3). A dedicated SO (not the mower's
    /// ToolDefinitionSO) by decision: liner stats — line width, paint strength,
    /// stroke recording — share nothing with the mower's cut steps/basket;
    /// merging them would build a god-object. TDD §5.3 does not forbid a
    /// definition type per tool.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Liner Tool Definition", fileName = "LinerTool_New")]
    public sealed class LinerToolDefinitionSO : ScriptableObject
    {
        public string toolName = "Push Liner";

        [Header("Paint")]
        [Tooltip("Painted line width in meters (FIFA lines are 0.10-0.12 m).")]
        public float lineWidthM = 0.12f;
        [Tooltip("Paint point distance in front of the player: under the cart model, just ahead of its rear wheels (PF_LineMarker root), so the line trails out between them. Base and Pro share the model, so they share this value.")]
        public float forwardOffsetM = 1.3f;
        [Tooltip("Target paint coverage (0-100) written under the cart.")]
        [Range(0, 100)] public int paintStrength = 100;

        [Header("Stroke recording")]
        [Tooltip("Minimum spacing between recorded stroke points (m); thins the polyline.")]
        public float minStrokePointSpacingM = 0.1f;

        [Header("Line guidance (M.3.5, GDD §4.2 equipment progression)")]
        [Tooltip("Strength of the ghost guide overlay while this liner is equipped: 0 = none, 1 = full. Amateur gear is weak; higher-tier liners ship a higher value — no code change.")]
        [Range(0f, 1f)] public float guidanceStrength01 = 0.35f;

        [Tooltip("The cart settles on the ideal line when it is closer than this (m). 0 = no help (M.10d).")]
        [Min(0f)] public float snapToGuideM = 0f;

        [Header("Durability / movement (M.5b upgrades)")]
        [Tooltip("Scales the nightly paint fade while this liner is owned (1 = base, 0.5 = twice as durable). 📌 Applied pitch-wide, not per stroke.")]
        [Range(0f, 1f)] public float paintFadeMultiplier = 1f;
        [Tooltip("Walk/sprint speed multiplier while the liner is equipped (1 = base).")]
        public float moveSpeedMultiplier = 1f;

        [Header("Visual (M.5b)")]
        [Tooltip("Cart model prefab. Empty = primitive placeholder; on an upgrade asset empty = keep the base liner's model.")]
        public GameObject modelPrefab;

        [Header("Progression (M.5b shop: price in ₺, tier that unlocks it)")]
        public int unlockTier = 1;
        public float price = 0f;
    }
}
