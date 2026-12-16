using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>
    /// OnSaveRequested (M.8, 📌 new channel): UI (pause menu) asks the save
    /// system to write the slot. The answer arrives on OnSaveCompleted.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Save Request Channel", fileName = "OnSaveRequested")]
    public sealed class SaveRequestEventChannelSO : EventChannelSO<SaveReason>
    {
    }
}
