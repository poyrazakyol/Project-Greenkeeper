using System;
using Greenkeeper.Pitch;
using UnityEngine;

namespace Greenkeeper.Tools
{
    /// <summary>
    /// Keeps the held tool out of the goal's posts and nets (M.10c). Only the
    /// tool's MODEL moves: the point that cuts, waters or paints stays where it
    /// was, so every cell and the whole goal line stay reachable. The model
    /// takes the smallest shift sideways or back toward the player that clears
    /// the net without reaching through it; when no allowed shift is enough,
    /// the player is pushed away from the net. Pure; EditMode tested.
    /// </summary>
    public sealed class ToolClearance
    {
        /// <summary>Tool height the sloping back net is measured at.</summary>
        private const float ToolHeightM = 1f;
        private const float StepM = 0.05f;
        private const float MaxPushM = 1.5f;

        /// <summary>Shift of the model in player space and the push on the player in world space.</summary>
        public readonly struct Result
        {
            /// <summary>x = sideways (right positive), z = forward (negative = toward the player).</summary>
            public readonly Vector3 LocalOffset;
            public readonly Vector3 PlayerPush;

            public Result(Vector3 localOffset, Vector3 playerPush)
            {
                LocalOffset = localOffset;
                PlayerPush = playerPush;
            }
        }

        private readonly float _maxBack;
        private readonly Vector2[] _shifts; // (sideways, back), smallest first

        public ToolClearance(float maxSideM, float maxBackM)
        {
            _maxBack = Mathf.Max(maxBackM, 0f);
            int side = Mathf.RoundToInt(Mathf.Max(maxSideM, 0f) / StepM);
            int back = Mathf.RoundToInt(_maxBack / StepM);
            _shifts = new Vector2[(2 * side + 1) * (back + 1)];
            int i = 0;
            for (int s = -side; s <= side; s++)
            {
                for (int b = 0; b <= back; b++)
                {
                    _shifts[i++] = new Vector2(s * StepM, b * StepM);
                }
            }
            Array.Sort(_shifts, (a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
        }

        /// <param name="player">Player position (world).</param>
        /// <param name="forward">Body forward (world, horizontal).</param>
        /// <param name="footprint">Tool outline in player space: x sideways, y forward (m).</param>
        /// <param name="halfLengthM">Half pitch length (goal line distance).</param>
        public Result Resolve(Vector3 player, Vector3 forward, Rect footprint, float halfLengthM)
        {
            // Mirror into one goal's frame: x = depth behind the goal line, y = world z.
            int side = player.x >= 0f ? 1 : -1;
            var p = new Vector2(side * player.x - halfLengthM, player.z);
            float reach = footprint.yMax + Mathf.Max(footprint.xMax, -footprint.xMin);
            if (p.x < -reach || Mathf.Abs(p.y) > GoalLayout.PostCentreM + reach)
            {
                return default;
            }
            Vector2 f = new Vector2(side * forward.x, forward.z).normalized;
            Vector2 r = new Vector2(side * forward.z, -forward.x).normalized;
            foreach (Vector2 shift in _shifts)
            {
                if (IsClear(p, f, r, footprint, shift))
                {
                    return new Result(new Vector3(shift.x, 0f, -shift.y), Vector3.zero);
                }
            }

            var pulledIn = new Vector2(0f, _maxBack);
            for (float d = StepM; d <= MaxPushM; d += StepM)
            {
                foreach (Vector2 dir in PushDirections)
                {
                    Vector2 q = p + dir * d;
                    if (IsClear(q, f, r, footprint, pulledIn) && !Crosses(p, q))
                    {
                        return new Result(new Vector3(0f, 0f, -_maxBack), new Vector3(side * dir.x * d, 0f, dir.y * d));
                    }
                }
            }
            return new Result(new Vector3(0f, 0f, -_maxBack), Vector3.zero);
        }

        private static readonly Vector2[] PushDirections = { Vector2.left, Vector2.up, Vector2.down };

        // One goal's nets as (depth, z) rectangles: two sides with their posts, and the back.
        private static readonly Rect[] Nets = BuildNets();

        private static Rect[] BuildNets()
        {
            const float w = GoalLayout.PostRadiusM;
            const float c = GoalLayout.PostCentreM;
            float back = GoalLayout.NetDepthAt(ToolHeightM);
            return new[]
            {
                Rect.MinMaxRect(0f, c - w, GoalLayout.NetDepthBottomM, c + w),
                Rect.MinMaxRect(0f, -c - w, GoalLayout.NetDepthBottomM, -c + w),
                Rect.MinMaxRect(back, -c, GoalLayout.NetDepthBottomM, c),
            };
        }

        private static bool IsClear(Vector2 p, Vector2 f, Vector2 r, Rect tool, Vector2 shift)
        {
            Vector2 centre = p + r * (tool.center.x + shift.x) + f * (tool.center.y - shift.y);
            Vector2 half = tool.size * 0.5f;
            foreach (Rect net in Nets)
            {
                if (Overlaps(centre, f, r, half, net))
                {
                    return false;
                }
            }
            return !Crosses(p, centre); // never on the far side of a net
        }

        /// <summary>Separating axis test: rotated rectangle against an axis-aligned one.</summary>
        private static bool Overlaps(Vector2 centre, Vector2 f, Vector2 r, Vector2 half, Rect box)
        {
            Vector2 d = box.center - centre;
            Vector2 b = box.size * 0.5f;
            return Mathf.Abs(d.x) < b.x + half.x * Mathf.Abs(r.x) + half.y * Mathf.Abs(f.x)
                && Mathf.Abs(d.y) < b.y + half.x * Mathf.Abs(r.y) + half.y * Mathf.Abs(f.y)
                && Mathf.Abs(Vector2.Dot(d, r)) < half.x + b.x * Mathf.Abs(r.x) + b.y * Mathf.Abs(r.y)
                && Mathf.Abs(Vector2.Dot(d, f)) < half.y + b.x * Mathf.Abs(f.x) + b.y * Mathf.Abs(f.y);
        }

        private static bool Crosses(Vector2 from, Vector2 to)
        {
            foreach (Rect net in Nets)
            {
                if (SegmentHits(from, to, net))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool SegmentHits(Vector2 a, Vector2 b, Rect box)
        {
            float t0 = 0f, t1 = 1f;
            Vector2 d = b - a;
            for (int axis = 0; axis < 2; axis++)
            {
                if (Mathf.Abs(d[axis]) < 1e-6f)
                {
                    if (a[axis] < box.min[axis] || a[axis] > box.max[axis])
                    {
                        return false;
                    }
                    continue;
                }
                float u = (box.min[axis] - a[axis]) / d[axis];
                float v = (box.max[axis] - a[axis]) / d[axis];
                t0 = Mathf.Max(t0, Mathf.Min(u, v));
                t1 = Mathf.Min(t1, Mathf.Max(u, v));
            }
            return t0 <= t1;
        }
    }
}
