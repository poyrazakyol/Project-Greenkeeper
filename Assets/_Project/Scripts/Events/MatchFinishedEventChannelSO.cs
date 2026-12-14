using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>
    /// OnMatchFinished channel (TDD §5.2, M.5a): raised by the match host after
    /// the simulated match wrote its damage. Listeners: morning summary, debug.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Match Finished Channel", fileName = "OnMatchFinished")]
    public sealed class MatchFinishedEventChannelSO : EventChannelSO<MatchDamageReport>
    {
    }
}
