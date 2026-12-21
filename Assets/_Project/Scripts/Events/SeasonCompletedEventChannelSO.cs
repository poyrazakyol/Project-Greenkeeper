using UnityEngine;

namespace Greenkeeper.Core.Events
{
    /// <summary>OnSeasonCompleted channel (M.8.5b): season host → season report card screen.</summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Events/Season Completed Channel", fileName = "OnSeasonCompleted")]
    public sealed class SeasonCompletedEventChannelSO : EventChannelSO<SeasonSummary>
    {
    }
}
