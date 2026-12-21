using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>OnMowerCutChanged channel (M.8.5a): tool host → player HUD cut-height line.</summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Mower Cut Channel", fileName = "OnMowerCutChanged")]
    public sealed class MowerCutEventChannelSO : EventChannelSO<MowerCutInfo>
    {
    }
}
