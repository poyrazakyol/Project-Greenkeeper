using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>
    /// OnSaveCompleted (M.8, 📌 new channel): the save system reports the
    /// finished (or failed) write — pause menu leaves for the main menu, the
    /// debug HUD shows sizes and timings.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Save Completed Channel", fileName = "OnSaveCompleted")]
    public sealed class SaveCompletedEventChannelSO : EventChannelSO<SaveOutcome>
    {
    }
}
