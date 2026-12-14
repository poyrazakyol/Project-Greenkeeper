using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>
    /// Integer channel (TDD §5.1 IntEventChannelSO). M.5b asset:
    /// OnPurchaseRequested (shop UI → economy), payload = shop offer index.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Int Channel", fileName = "OnIntEvent")]
    public sealed class IntEventChannelSO : EventChannelSO<int>
    {
    }
}
