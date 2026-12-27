using UnityEngine;

namespace Greenkeeper.Pitch
{
    /// <summary>
    /// Makes both goals solid for the player (M.10c). Built at Awake from the
    /// stadium asset, the same way as <see cref="PitchBoundary"/>: colliders
    /// only, on the Ignore Raycast layer. The shapes come from
    /// <see cref="GoalLayout"/>.
    /// </summary>
    public sealed class GoalColliders : MonoBehaviour
    {
        [SerializeField] private StadiumDefinitionSO _stadium;

        private void Awake()
        {
            if (_stadium == null)
            {
                Debug.LogWarning("[GoalColliders] No stadium definition; goals stay open.");
                return;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                foreach (PitchBoundary.Box box in GoalLayout.Boxes(_stadium.pitchLengthM * 0.5f, _stadium.boundaryMarginM, side))
                {
                    var go = new GameObject("Goal_" + box.Name) { layer = PitchBoundary.IgnoreRaycastLayer };
                    go.transform.SetParent(transform, false);
                    go.transform.position = box.Center;
                    go.AddComponent<BoxCollider>().size = box.Size;
                }
            }
        }
    }
}
