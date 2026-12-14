using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>
    /// Contract channel (M.5a, TDD §5.1 pattern). Two assets use it:
    /// OnContractOffered (contract controller → contract panel) and
    /// OnContractAccepted (contract controller → match schedule, inspection).
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Contract Channel", fileName = "OnContractEvent")]
    public sealed class ContractEventChannelSO : EventChannelSO<ContractInfo>
    {
    }
}
