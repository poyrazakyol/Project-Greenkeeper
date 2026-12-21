using UnityEngine;

namespace Greenkeeper.Pitch
{
    /// <summary>
    /// Invisible play-area boundary (M.8.5a): four walls at the pitch lines
    /// plus <see cref="StadiumDefinitionSO.boundaryMarginM"/>, and a floor
    /// under the margin (the ground mesh covers only the pitch). Built at
    /// Awake from the stadium asset, so the margin is a single data value.
    /// Colliders only — no renderer; on the Ignore Raycast layer so a future
    /// aim ray never lands on a wall. Tool models carry no colliders, so the
    /// mower and liner never snag; the player slides along the walls.
    /// </summary>
    public sealed class PitchBoundary : MonoBehaviour
    {
        public const int IgnoreRaycastLayer = 2;

        [SerializeField] private StadiumDefinitionSO _stadium;
        [SerializeField, Min(1f)] private float _wallHeightM = 4f;
        [SerializeField, Min(0.1f)] private float _wallThicknessM = 1f;
        [SerializeField, Min(0.1f)] private float _floorThicknessM = 1f;

        /// <summary>Centre and size of one collider box (world space, boundary at the origin).</summary>
        public readonly struct Box
        {
            public readonly string Name;
            public readonly Vector3 Center;
            public readonly Vector3 Size;

            public Box(string name, Vector3 center, Vector3 size)
            {
                Name = name;
                Center = center;
                Size = size;
            }
        }

        /// <summary>
        /// Floor (top at y = 0, exactly the play area) and four walls just
        /// outside it; the X walls are lengthened by the thickness so the
        /// corners are closed.
        /// </summary>
        public static Box[] Layout(Vector2 halfExtents, float wallHeight, float wallThickness, float floorThickness)
        {
            float hx = halfExtents.x;
            float hz = halfExtents.y;
            float t = wallThickness;
            float wallY = wallHeight * 0.5f - floorThickness * 0.5f;
            float wallH = wallHeight + floorThickness;
            return new[]
            {
                new Box("Floor", new Vector3(0f, -floorThickness * 0.5f, 0f), new Vector3(2f * hx, floorThickness, 2f * hz)),
                new Box("Wall_PosX", new Vector3(hx + t * 0.5f, wallY, 0f), new Vector3(t, wallH, 2f * hz + 2f * t)),
                new Box("Wall_NegX", new Vector3(-hx - t * 0.5f, wallY, 0f), new Vector3(t, wallH, 2f * hz + 2f * t)),
                new Box("Wall_PosZ", new Vector3(0f, wallY, hz + t * 0.5f), new Vector3(2f * hx, wallH, t)),
                new Box("Wall_NegZ", new Vector3(0f, wallY, -hz - t * 0.5f), new Vector3(2f * hx, wallH, t)),
            };
        }

        private void Awake()
        {
            if (_stadium == null)
            {
                Debug.LogWarning("[PitchBoundary] No stadium definition; no boundary built.");
                return;
            }
            foreach (Box box in Layout(_stadium.PlayAreaHalfExtentsM, _wallHeightM, _wallThicknessM, _floorThicknessM))
            {
                var go = new GameObject("Boundary_" + box.Name) { layer = IgnoreRaycastLayer };
                go.transform.SetParent(transform, false);
                go.transform.position = box.Center;
                go.AddComponent<BoxCollider>().size = box.Size;
            }
        }
    }
}
