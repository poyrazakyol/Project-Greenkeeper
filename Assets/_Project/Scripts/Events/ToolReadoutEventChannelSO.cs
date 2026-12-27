using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>OnToolReadout channel (M.10b): held-tool publisher → player HUD.</summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Tool Readout Channel", fileName = "OnToolReadout")]
    public sealed class ToolReadoutEventChannelSO : EventChannelSO<ToolReadout>
    {
    }
}
