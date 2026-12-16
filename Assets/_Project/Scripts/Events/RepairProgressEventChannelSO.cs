using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>
    /// OnRepairProgress channel (M.6 polish): Gameplay tracker → player HUD
    /// and fork audio.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Repair Progress Channel", fileName = "OnRepairProgress")]
    public sealed class RepairProgressEventChannelSO : EventChannelSO<RepairProgress>
    {
    }
}
