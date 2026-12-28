using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>Daily event data (GDD §3.2.8, M.10d).</summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Day Event Profile", fileName = "DayEvents_New")]
    public sealed class DayEventProfileSO : ScriptableObject
    {
        [Tooltip("Chance of an event on a day with easy weather (youth training or moles).")]
        [Range(0f, 1f)] public float eventChance = 0.4f;
        [Tooltip("Share of those events that are moles; the rest is youth training.")]
        [Range(0f, 1f)] public float molesShare = 0.5f;

        [Header("Derby")]
        [Min(1)] public int derbyMinTier = 2;
        [Tooltip("Chance that a match may be a derby. Never the contract's first match, never two in a row.")]
        [Range(0f, 1f)] public float derbyChance = 0.5f;
        [Tooltip("Points every grade is harder to reach.")]
        [Range(0f, 20f)] public float derbyGradeOffset = 4f;
        [Min(1f)] public float derbyPayMultiplier = 1.6f;

        [Header("Youth training (the zone wears that evening)")]
        [Min(5f)] public float trainingLengthM = 34f;
        [Min(5f)] public float trainingWidthM = 26f;
        [Tooltip("Match damage strength inside the zone (1 = a match).")]
        [Range(0f, 1f)] public float trainingIntensity = 0.5f;
        [Tooltip("Even player density of the zone, instead of the match's lanes.")]
        [Range(0f, 1f)] public float trainingDensity = 0.7f;

        [Header("Moles (heaps at dawn)")]
        [Min(1)] public int heapsMin = 5;
        [Min(1)] public int heapsMax = 8;
        [Min(0.1f)] public float heapRadiusM = 0.6f;
        [Range(1, 100)] public int heapDamage = 75;
        [Tooltip("The heap is gone once no cell under it has this much damage left.")]
        [Range(1, 100)] public int heapGoneBelowDamage = 20;
        [Min(1f)] public float heapSpacingM = 9f;
        [Tooltip("Heaps keep this distance from the lines (m).")]
        [Min(0f)] public float heapEdgeM = 3f;

        private void OnValidate()
        {
            heapsMax = Mathf.Max(heapsMin, heapsMax);
        }
    }
}
