using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>
    /// Bool payload channel (TDD §5.1), e.g. OnUiModalChanged: a modal screen
    /// (report card) opened (true) or closed (false). Player input listens to
    /// release the cursor and suspend the Player action map.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Bool Channel", fileName = "OnBoolEvent")]
    public sealed class BoolEventChannelSO : EventChannelSO<bool>
    {
    }
}
