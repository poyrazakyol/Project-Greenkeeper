using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>
    /// OnInspectionCompleted channel (TDD §5.1/§5.2): raised once per
    /// inspection with the report card. Listeners: report card UI (M.4);
    /// economy and reputation join at M.7.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Grade Channel", fileName = "OnInspectionCompleted")]
    public sealed class GradeEventChannelSO : EventChannelSO<InspectionReport>
    {
    }
}
