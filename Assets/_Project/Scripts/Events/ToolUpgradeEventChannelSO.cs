using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>
    /// OnToolUpgraded channel (M.5b, 📌 not in TDD §5.2): economy → player tool
    /// host after a purchase. The payload is the upgrade's tool definition
    /// asset typed as ScriptableObject — Core cannot see the Tools assembly;
    /// the tool host matches the concrete definition type.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Tool Upgrade Channel", fileName = "OnToolUpgraded")]
    public sealed class ToolUpgradeEventChannelSO : EventChannelSO<ScriptableObject>
    {
    }
}
