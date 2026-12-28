using System;
using System.Collections.Generic;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    public enum StadiumPropKind
    {
        Goal,
        CornerFlag,
        FencePanel,
        AdBoard,
        FloodlightPole,
        ToolShed,
        Dugout,
        Stand,
        Tree
    }

    /// <summary>One placed prop: pivot on the ground, +Z is its front.</summary>
    public readonly struct StadiumProp
    {
        public readonly StadiumPropKind Kind;
        public readonly Vector3 Position;
        public readonly float YawDeg;
        /// <summary>Free for trees, Y only for poles, X only for fence panels.</summary>
        public readonly Vector3 Scale;
        /// <summary>Picks the ad on a board; free for other kinds.</summary>
        public readonly int Variant;

        public StadiumProp(StadiumPropKind kind, Vector3 position, float yawDeg, Vector3 scale, int variant = 0)
        {
            Kind = kind;
            Position = position;
            YawDeg = yawDeg;
            Scale = scale;
            Variant = variant;
        }
    }

    /// <summary>What a career tier's surroundings consist of (data in StadiumEnvironmentSO).</summary>
    [Serializable]
    public struct StadiumTierLayout
    {
        [Tooltip("Boards per goal end, spread either side of the goal.")]
        [Min(0)] public int boardsPerEnd;
        [Tooltip("Boards along the touchline without the dugouts.")]
        [Min(0)] public int boardsFarSide;
        [Tooltip("Boards along the dugout touchline (slots over the dugouts and the shed stay empty).")]
        [Min(0)] public int boardsDugoutSide;
        [Tooltip("Play-area boundary to the fence line (m).")]
        [Min(1f)] public float fenceGapM;
        [Tooltip("2 = one per touchline (diagonal), 4 = one per corner.")]
        [Min(0)] public int poleCount;
        [Min(1f)] public float poleHeightM;
        [Tooltip("Stand blocks on the dugout side, centred on the halfway line.")]
        [Min(0)] public int standBlocks;
        [Min(0)] public int treeCount;
        [Tooltip("Depth of the tree belt behind the fence (m).")]
        [Min(1f)] public float treeBeltM;
    }

    /// <summary>Prop footprints the layout needs (data in StadiumEnvironmentSO).</summary>
    [Serializable]
    public struct StadiumPropSizes
    {
        [Min(0.5f)] public float boardWidthM;
        [Min(0.5f)] public float fencePanelM;
        [Min(1f)] public float dugoutWidthM;
        [Min(1f)] public float shedWidthM;
        [Min(1f)] public float standWidthM;
        [Header("Boundary to the prop's centre line (m)")]
        [Min(0f)] public float boardGapM;
        [Min(0f)] public float dugoutGapM;
        [Min(0f)] public float shedGapM;
        [Min(0f)] public float standGapM;
        [Tooltip("Modelled height of the floodlight pole; tier heights scale it.")]
        [Min(1f)] public float poleModelHeightM;
        [Header("Shadow sizes (M.10d: shaded turf dries slower)")]
        [Min(0f)] public float treeCrownCentreM;
        [Min(0.1f)] public float treeCrownRadiusM;
        [Min(0.1f)] public float treeCrownHalfHeightM;
        [Min(0.1f)] public float standHeightM;
        [Min(0.1f)] public float standDepthM;
    }

    /// <summary>
    /// Places the stadium surroundings (M.10a) from the pitch size alone — no
    /// fixed coordinates, so a smaller pitch (M.10d) moves everything with it.
    /// Pitch centred on the origin, length on X, width on Z; dugouts, shed and
    /// stand on the +Z side. Pure and deterministic; EditMode tested. Props
    /// other than goals and flags stay outside the walkable area.
    /// </summary>
    public static class StadiumLayout
    {
        /// <summary>Goals and corner flags: the same for every tier.</summary>
        public static List<StadiumProp> Shared(Vector2 pitchHalf)
        {
            var props = new List<StadiumProp>
            {
                new StadiumProp(StadiumPropKind.Goal, new Vector3(pitchHalf.x, 0f, 0f), -90f, Vector3.one),
                new StadiumProp(StadiumPropKind.Goal, new Vector3(-pitchHalf.x, 0f, 0f), 90f, Vector3.one),
            };
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    props.Add(new StadiumProp(StadiumPropKind.CornerFlag,
                        new Vector3(sx * pitchHalf.x, 0f, sz * pitchHalf.y), sx > 0 ? 180f : 0f, Vector3.one));
                }
            }
            return props;
        }

        /// <summary>Everything outside the walkable area for one tier.</summary>
        public static List<StadiumProp> Tier(Vector2 pitchHalf, float marginM, in StadiumTierLayout tier,
            in StadiumPropSizes sizes, uint seed)
        {
            var props = new List<StadiumProp>();
            Vector2 play = pitchHalf + new Vector2(marginM, marginM);
            Vector2 fence = play + new Vector2(tier.fenceGapM, tier.fenceGapM);

            // Dugouts either side of the halfway line, shed toward the +X corner.
            float dugoutX = pitchHalf.x * 0.16f;
            float shedX = pitchHalf.x * 0.86f;
            props.Add(new StadiumProp(StadiumPropKind.Dugout, new Vector3(-dugoutX, 0f, play.y + sizes.dugoutGapM), 180f, Vector3.one));
            props.Add(new StadiumProp(StadiumPropKind.Dugout, new Vector3(dugoutX, 0f, play.y + sizes.dugoutGapM), 180f, Vector3.one));
            props.Add(new StadiumProp(StadiumPropKind.ToolShed, new Vector3(shedX, 0f, play.y + sizes.shedGapM), 180f, Vector3.one));

            AddBoards(props, play, pitchHalf, tier, sizes, dugoutX, shedX);
            AddFence(props, fence, sizes.fencePanelM);
            AddPoles(props, pitchHalf, fence, tier, sizes);

            for (int i = 0; i < tier.standBlocks; i++)
            {
                float x = (i - (tier.standBlocks - 1) * 0.5f) * sizes.standWidthM;
                props.Add(new StadiumProp(StadiumPropKind.Stand, new Vector3(x, 0f, play.y + sizes.standGapM), 180f, Vector3.one));
            }

            AddTrees(props, fence, tier, seed);
            return props;
        }

        /// <summary>
        /// Fuel point (M.10d): under the shed's window, just outside the walkable
        /// area, so nobody bumps into it. The same for every tier.
        /// </summary>
        public static Vector3 FuelPoint(Vector2 pitchHalf, float marginM) =>
            new Vector3(pitchHalf.x * 0.86f - 1.1f, 0f, pitchHalf.y + marginM + 0.45f);

        private static void AddBoards(List<StadiumProp> props, Vector2 play, Vector2 pitchHalf, in StadiumTierLayout tier,
            in StadiumPropSizes sizes, float dugoutX, float shedX)
        {
            int variant = 0;
            float x = play.x + sizes.boardGapM;
            float z = play.y + sizes.boardGapM;
            for (int side = -1; side <= 1; side += 2)
            {
                foreach (float along in Slots(tier.boardsPerEnd, pitchHalf.y, sizes.boardWidthM))
                {
                    props.Add(new StadiumProp(StadiumPropKind.AdBoard, new Vector3(side * x, 0f, along), side > 0 ? -90f : 90f,
                        Vector3.one, variant++));
                }
            }
            foreach (float along in Slots(tier.boardsFarSide, pitchHalf.x, sizes.boardWidthM))
            {
                props.Add(new StadiumProp(StadiumPropKind.AdBoard, new Vector3(along, 0f, -z), 0f, Vector3.one, variant++));
            }
            float half = sizes.boardWidthM * 0.5f;
            foreach (float along in Slots(tier.boardsDugoutSide, pitchHalf.x, sizes.boardWidthM))
            {
                bool blocked = Mathf.Abs(Mathf.Abs(along) - dugoutX) < half + sizes.dugoutWidthM * 0.5f
                    || Mathf.Abs(along - shedX) < half + sizes.shedWidthM * 0.5f;
                if (!blocked)
                {
                    props.Add(new StadiumProp(StadiumPropKind.AdBoard, new Vector3(along, 0f, z), 180f, Vector3.one, variant++));
                }
            }
        }

        /// <summary>Evenly spread centres in [-half, half]; never more than fit side by side.</summary>
        public static IEnumerable<float> Slots(int count, float half, float width)
        {
            count = Mathf.Min(count, Mathf.FloorToInt(2f * half / width));
            for (int i = 0; i < count; i++)
            {
                yield return -half + (i + 0.5f) * (2f * half / count);
            }
        }

        private static void AddFence(List<StadiumProp> props, Vector2 fence, float panelM)
        {
            // Panels stretch a little so a whole number closes each side exactly.
            int nx = Mathf.Max(1, Mathf.RoundToInt(2f * fence.x / panelM));
            int nz = Mathf.Max(1, Mathf.RoundToInt(2f * fence.y / panelM));
            float wx = 2f * fence.x / nx;
            float wz = 2f * fence.y / nz;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < nx; i++)
                {
                    props.Add(new StadiumProp(StadiumPropKind.FencePanel,
                        new Vector3(-fence.x + (i + 0.5f) * wx, 0f, side * fence.y), side > 0 ? 180f : 0f,
                        new Vector3(wx / panelM, 1f, 1f)));
                }
                for (int i = 0; i < nz; i++)
                {
                    props.Add(new StadiumProp(StadiumPropKind.FencePanel,
                        new Vector3(side * fence.x, 0f, -fence.y + (i + 0.5f) * wz), side > 0 ? -90f : 90f,
                        new Vector3(wz / panelM, 1f, 1f)));
                }
            }
        }

        private static void AddPoles(List<StadiumProp> props, Vector2 pitchHalf, Vector2 fence, in StadiumTierLayout tier,
            in StadiumPropSizes sizes)
        {
            var scale = new Vector3(1f, tier.poleHeightM / sizes.poleModelHeightM, 1f);
            float x = pitchHalf.x * (tier.poleCount > 2 ? 1f : 0.7f);
            float z = fence.y - 0.8f;
            for (int i = 0; i < tier.poleCount && i < 4; i++)
            {
                // Two poles stand diagonally opposite, four take the corners.
                float sx = i == 0 || i == 2 ? 1f : -1f;
                float sz = i == 0 || i == 3 ? 1f : -1f;
                var position = new Vector3(sx * x, 0f, sz * z);
                float yaw = Mathf.Atan2(-position.x * 0.6f, -position.z) * Mathf.Rad2Deg;
                props.Add(new StadiumProp(StadiumPropKind.FloodlightPole, position, yaw, scale));
            }
        }

        private static void AddTrees(List<StadiumProp> props, Vector2 fence, in StadiumTierLayout tier, uint seed)
        {
            float perimeter = 4f * (fence.x + fence.y);
            for (int i = 0; i < tier.treeCount; i++)
            {
                uint h = seed + (uint)i * 5u;
                float along = (i + 0.9f * (Hash01(h) - 0.5f)) / tier.treeCount * perimeter;
                float depth = 3.5f + Hash01(h + 1u) * Hash01(h + 2u) * tier.treeBeltM;
                float size = Mathf.Lerp(0.62f, 1.45f, Hash01(h + 3u));
                // Slim and wide crowns, so one model does not read as copies.
                float width = size * Mathf.Lerp(0.8f, 1.2f, Hash01(h * 31u + 17u));
                float depthScale = width * Mathf.Lerp(0.85f, 1.15f, Hash01(h * 57u + 5u));
                props.Add(new StadiumProp(StadiumPropKind.Tree, OnPerimeter(along, fence, depth),
                    Hash01(h + 4u) * 360f, new Vector3(width, size, depthScale), i));
            }
        }

        private static Vector3 OnPerimeter(float along, Vector2 half, float outward)
        {
            float lx = 2f * half.x;
            float lz = 2f * half.y;
            along = Mathf.Repeat(along, 2f * (lx + lz));
            if (along < lx)
            {
                return new Vector3(-half.x + along, 0f, half.y + outward);
            }
            along -= lx;
            if (along < lz)
            {
                return new Vector3(half.x + outward, 0f, half.y - along);
            }
            along -= lz;
            if (along < lx)
            {
                return new Vector3(half.x - along, 0f, -half.y - outward);
            }
            return new Vector3(-half.x - outward, 0f, -half.y + (along - lx));
        }

        private static float Hash01(uint n)
        {
            n = n * 747796405u + 2891336453u;
            n = ((n >> (int)((n >> 28) + 4u)) ^ n) * 277803737u;
            n = (n >> 22) ^ n;
            return n * (1f / 4294967296f);
        }
    }
}
