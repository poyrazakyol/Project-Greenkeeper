using System.Collections.Generic;
using UnityEngine;

namespace Greenkeeper.Pitch
{
    /// <summary>
    /// Goal dimensions and what they block (M.10c). One source for the goal
    /// model (StadiumPropBuilder), the player colliders (GoalColliders) and the
    /// tool clearance. Goals stand at x = ±half pitch length, centred on z = 0,
    /// open toward the pitch. "Depth" is metres behind the goal line.
    /// The net slopes, so the player is stopped where it passes head height:
    /// neither the body nor the camera goes through it. The strip between the
    /// net and the play-area wall is solid too, so nobody gets stuck there.
    /// Pure; EditMode tested.
    /// </summary>
    public static class GoalLayout
    {
        // FIFA: 7.32 x 2.44 m inside the posts, 12 cm posts, net 2 m deep.
        public const float HalfWidthM = 3.66f;
        public const float HeightM = 2.44f;
        public const float PostRadiusM = 0.06f;
        public const float NetDepthTopM = 0.9f;
        public const float NetDepthBottomM = 2f;

        /// <summary>Centre line of the posts and side nets, metres from the goal's middle.</summary>
        public const float PostCentreM = HalfWidthM + PostRadiusM;

        /// <summary>Player height the back stop is measured at (CharacterController height).</summary>
        public const float HeadHeightM = 1.8f;

        private const float NetThicknessM = 0.06f;

        /// <summary>Depth of the sloping back net at a height above the ground.</summary>
        public static float NetDepthAt(float heightM) =>
            Mathf.Lerp(NetDepthBottomM, NetDepthTopM, Mathf.Clamp01(heightM / HeightM));

        /// <summary>Depth at which the player is stopped inside the goal.</summary>
        public static float BackStopDepthM => NetDepthAt(HeadHeightM);

        /// <summary>
        /// Colliders of one goal in world space (<paramref name="side"/> +1 or
        /// -1 picks the end): two posts, the crossbar, two side nets and the
        /// solid block from the back stop to the play-area wall.
        /// </summary>
        public static PitchBoundary.Box[] Boxes(float halfLengthM, float marginM, int side)
        {
            const float post = PostRadiusM * 2f;
            float back = BackStopDepthM;
            float netLength = back - post;
            float blockLength = Mathf.Max(marginM - back, 0.1f);
            float width = 2f * (PostCentreM + NetThicknessM * 0.5f);
            string end = side > 0 ? "PosX_" : "NegX_";
            var boxes = new List<PitchBoundary.Box>(6);
            for (int z = -1; z <= 1; z += 2)
            {
                string at = z > 0 ? "PosZ" : "NegZ";
                boxes.Add(new PitchBoundary.Box(end + "Post_" + at,
                    At(halfLengthM, side, PostRadiusM, (HeightM + post) * 0.5f, z * PostCentreM),
                    new Vector3(post, HeightM + post, post)));
                boxes.Add(new PitchBoundary.Box(end + "SideNet_" + at,
                    At(halfLengthM, side, post + netLength * 0.5f, HeightM * 0.5f, z * PostCentreM),
                    new Vector3(netLength, HeightM, NetThicknessM)));
            }
            boxes.Add(new PitchBoundary.Box(end + "Crossbar",
                At(halfLengthM, side, PostRadiusM, HeightM + PostRadiusM, 0f),
                new Vector3(post, post, 2f * PostCentreM)));
            boxes.Add(new PitchBoundary.Box(end + "Back",
                At(halfLengthM, side, back + blockLength * 0.5f, HeightM * 0.5f, 0f),
                new Vector3(blockLength, HeightM, width)));
            return boxes.ToArray();
        }

        private static Vector3 At(float halfLengthM, int side, float depth, float y, float z) =>
            new Vector3(side * (halfLengthM + depth), y, z);

        /// <summary>True when a standing player (circle on the ground) would touch a goal.</summary>
        public static bool Blocks(Vector3 position, float radiusM, float halfLengthM, float marginM)
        {
            int side = position.x >= 0f ? 1 : -1;
            foreach (PitchBoundary.Box box in Boxes(halfLengthM, marginM, side))
            {
                if (box.Center.y - box.Size.y * 0.5f > HeadHeightM)
                {
                    continue; // crossbar: over the player's head
                }
                float dx = Mathf.Max(Mathf.Abs(position.x - box.Center.x) - box.Size.x * 0.5f, 0f);
                float dz = Mathf.Max(Mathf.Abs(position.z - box.Center.z) - box.Size.z * 0.5f, 0f);
                if (dx * dx + dz * dz < radiusM * radiusM)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Where to put a player who would stand inside a goal's solid parts
        /// (a save from before the goals were solid): unchanged when free, else
        /// the closest free spot in front of, beside or inside the goal.
        /// </summary>
        public static Vector3 NearestFree(Vector3 position, float radiusM, float halfLengthM, float marginM)
        {
            if (!Blocks(position, radiusM, halfLengthM, marginM))
            {
                return position;
            }
            const float slack = 0.05f;
            int side = position.x >= 0f ? 1 : -1;
            float outside = PostCentreM + PostRadiusM + radiusM + slack;
            float inside = PostCentreM - PostRadiusM - radiusM - slack;
            float deepest = BackStopDepthM - radiusM - slack;
            float depth = side * position.x - halfLengthM;
            float zSign = position.z >= 0f ? 1f : -1f;
            var candidates = new[]
            {
                new Vector3(side * (halfLengthM - radiusM - slack), position.y, position.z),
                new Vector3(position.x, position.y, zSign * outside),
                new Vector3(side * (halfLengthM + Mathf.Min(depth, deepest)), position.y, Mathf.Clamp(position.z, -inside, inside)),
            };
            Vector3 best = candidates[0];
            float bestSq = float.MaxValue;
            foreach (Vector3 c in candidates)
            {
                float sq = (c - position).sqrMagnitude;
                if (sq < bestSq && !Blocks(c, radiusM, halfLengthM, marginM))
                {
                    best = c;
                    bestSq = sq;
                }
            }
            return best;
        }
    }
}
