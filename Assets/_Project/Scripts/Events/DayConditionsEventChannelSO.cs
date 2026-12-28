using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>OnDayConditions channel (M.10d): day plan host → inspection, economy, tools, HUD, morning note.</summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Day Conditions Channel", fileName = "OnDayConditions")]
    public sealed class DayConditionsEventChannelSO : EventChannelSO<DayConditions>
    {
    }
}
