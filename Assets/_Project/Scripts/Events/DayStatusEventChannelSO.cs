using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>OnDayStatus channel (M.8.5a): day-end pipeline host → player HUD day indicator.</summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Day Status Channel", fileName = "OnDayStatus")]
    public sealed class DayStatusEventChannelSO : EventChannelSO<DayStatus>
    {
    }
}
