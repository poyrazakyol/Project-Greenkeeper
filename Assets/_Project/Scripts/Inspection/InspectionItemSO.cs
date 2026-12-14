using Greenkeeper.Core;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// One report card item (TDD §5.3): which measurement it is, its card
    /// label and the inspector's comment pool per grade band (GDD §6.3 —
    /// light situational humour). Weights and score curves are per league
    /// (LeagueStandardSO, M.4 📌), so the same item reads stricter higher up.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Inspection Item", fileName = "InspectionItem_New")]
    public sealed class InspectionItemSO : ScriptableObject
    {
        public InspectionItemKind kind;
        public string displayName = "Kalem";

        [Tooltip("Comment pool when this item grades B or better.")]
        [TextArea] public string[] goodLines = new string[0];
        [Tooltip("Comment pool for C and D.")]
        [TextArea] public string[] okLines = new string[0];
        [Tooltip("Comment pool for F.")]
        [TextArea] public string[] badLines = new string[0];
        [Tooltip("Comment pool when the item was not attempted at all (lines: zero coverage). Empty = use the grade band pools.")]
        [TextArea] public string[] absentLines = new string[0];

        /// <summary>Pools indexed by FeedbackBand (good, ok, bad, absent).</summary>
        public string[][] Pools => new[] { goodLines, okLines, badLines, absentLines };
    }
}
