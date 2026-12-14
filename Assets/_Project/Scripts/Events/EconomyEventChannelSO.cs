using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>
    /// OnEconomyChanged channel (TDD §5.1/§5.2, M.5b): economy → HUD, report
    /// card, morning summary, shop. Payload is the full economy snapshot.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Economy Channel", fileName = "OnEconomyChanged")]
    public sealed class EconomyEventChannelSO : EventChannelSO<EconomyDelta>
    {
    }
}
