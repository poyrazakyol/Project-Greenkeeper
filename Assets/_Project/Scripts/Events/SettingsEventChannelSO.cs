using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>
    /// OnSettingsChanged (M.8b, 📌 new channel): the settings panel publishes
    /// the stored values; appliers (FOV, mouse, volume) react live.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Settings Channel", fileName = "OnSettingsChanged")]
    public sealed class SettingsEventChannelSO : EventChannelSO<GameSettings>
    {
    }
}
