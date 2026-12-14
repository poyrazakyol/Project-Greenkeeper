using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Match calendar data (TDD §8 SeasonCalendarSO, M.5a). A contract refers
    /// to one; matches are counted from the day the contract is accepted.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Season Calendar", fileName = "SeasonCalendar_Default")]
    public sealed class SeasonCalendarSO : ScriptableObject
    {
        [Tooltip("Days from contract start to the first match (2 = two prep days, first match on day 3).")]
        [Min(0)] public int firstMatchOffsetDays = 2;

        [Tooltip("Days between matches (3 = a match every third day).")]
        [Min(1)] public int matchIntervalDays = 3;
    }
}
