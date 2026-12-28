using UnityEngine;

namespace Greenkeeper.Tools
{
    /// <summary>
    /// Portable sprinkler (GDD §3.1.4, TDD §4.4, M.10d): put down, waters the
    /// turf around it on its own, taken back by hand. It never stops by
    /// itself, so a forgotten one floods its circle; it rests at day end.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Sprinkler Definition", fileName = "Sprinkler_New")]
    public sealed class SprinklerDefinitionSO : ScriptableObject
    {
        public string toolName = "Sprinkler";

        [Tooltip("Sprinklers the player has in total with this kit.")]
        [Min(1)] public int count = 2;
        [Tooltip("Radius of the watered circle (m).")]
        [Min(1f)] public float radiusM = 11f;
        [Tooltip("Moisture units (0-100) every cell in the circle gains per game second.")]
        [Min(0f)] public float moisturePerSecond = 0.22f;
        [Tooltip("Seconds to put one down or pick it up.")]
        [Min(0f)] public float handlingSeconds = 1f;

        [Tooltip("Farthest aimed spot (m).")]
        [Min(0.5f)] public float placeRangeM = 4f;
        [Tooltip("How near the player must stand to pick one up (m).")]
        [Min(0.5f)] public float pickUpReachM = 2.5f;
        [Tooltip("Least distance between two sprinklers (m).")]
        [Min(0f)] public float minSpacingM = 1f;

        [Header("Visual")]
        [Tooltip("Model; a child named Head turns.")]
        public GameObject modelPrefab;

        [Header("Progression (price in ₺, tier that unlocks it)")]
        public int unlockTier = 1;
        public float price = 0f;
    }
}
