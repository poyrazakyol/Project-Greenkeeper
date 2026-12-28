using System.Collections.Generic;
using Greenkeeper.Pitch;
using Unity.Mathematics;
using UnityEngine;

namespace Greenkeeper.Tools
{
    /// <summary>
    /// One-third rule data of a mower (GDD §3.1.1, M.10d; ToolDefinitionSO
    /// holds the values). A default struct switches the rule off.
    /// </summary>
    public struct CutStressParams
    {
        /// <summary>Share of the blade the HUD calls safe (1/3).</summary>
        public float SafeFraction;
        /// <summary>Share from which a cell really suffers. Looser than SafeFraction, so blades the HUD did not see are covered.</summary>
        public float StressFraction;
        /// <summary>Share at which the damage is full.</summary>
        public float FullFraction;
        public int MinHealthLoss;
        public int MaxHealthLoss;
        /// <summary>Cutting alone never takes health below this, so a stressed cell is back in one or two nights.</summary>
        public int HealthFloor;
    }

    /// <summary>
    /// Pure one-third rule (GDD §3.1.1, TDD §4.2): what a pass costs the turf
    /// and which cut height is safe here. The rule looks at one pass; mowing
    /// high first and lower on a second pass of the same day is allowed (a
    /// deliberate simplification, GDD §3.1.1).
    /// </summary>
    public static class CutStress
    {
        /// <summary>Health lost by cutting <paramref name="heightMm"/> grass down to <paramref name="cutHeightMm"/> in one pass.</summary>
        public static int HealthLoss(float heightMm, float cutHeightMm, in CutStressParams p)
        {
            if (p.StressFraction <= 0f || heightMm <= 0f || cutHeightMm >= heightMm)
            {
                return 0;
            }
            float fraction = (heightMm - cutHeightMm) / heightMm;
            if (fraction <= p.StressFraction)
            {
                return 0;
            }
            float severity = p.FullFraction > p.StressFraction
                ? math.saturate((fraction - p.StressFraction) / (p.FullFraction - p.StressFraction))
                : 1f;
            return (int)math.round(math.lerp(p.MinHealthLoss, p.MaxHealthLoss, severity));
        }

        /// <summary>
        /// Lowest cut step that takes at most a third off the tallest blade
        /// here; the highest step when even that is too low.
        /// </summary>
        public static float SafeStepMm(float tallestMm, float[] stepsMm, in CutStressParams p)
        {
            float limit = tallestMm * (1f - p.SafeFraction);
            float best = float.MaxValue;
            float highest = 0f;
            for (int i = 0; i < stepsMm.Length; i++)
            {
                highest = math.max(highest, stepsMm[i]);
                if (stepsMm[i] >= limit - 1e-3f && stepsMm[i] < best)
                {
                    best = stepsMm[i];
                }
            }
            return best < float.MaxValue ? best : highest;
        }

        /// <summary>
        /// Cut step to choose for the target window: the first one from the
        /// middle of the window up, so a night of growth does not leave it;
        /// never below the safe step. The safe step itself when the target is
        /// out of reach in one pass.
        /// </summary>
        public static float AdvisedStepMm(float safeMm, float targetMinMm, float targetMaxMm, float[] stepsMm)
        {
            if (safeMm > targetMaxMm)
            {
                return safeMm;
            }
            float middle = 0.5f * (targetMinMm + targetMaxMm);
            float up = float.MaxValue;
            float down = safeMm;
            for (int i = 0; i < stepsMm.Length; i++)
            {
                float step = stepsMm[i];
                if (step < safeMm - 1e-3f || step > targetMaxMm + 1e-3f)
                {
                    continue;
                }
                if (step >= middle - 1e-3f)
                {
                    up = math.min(up, step);
                }
                else
                {
                    down = math.max(down, step);
                }
            }
            return up < float.MaxValue ? up : down;
        }

        /// <summary>
        /// Tallest grass (mm) the blade meets on its next metres: straight
        /// ahead, and in the direction of travel when the player walks sideways
        /// or backwards. 0 outside the grid.
        /// </summary>
        /// <param name="moved">Way of the player since the last reading.</param>
        public static float TallestAheadMm(PitchGrid grid, Vector3 deck, Vector3 forward, Vector3 moved, float lookAheadM,
            float bladeRadiusM, List<Vector2Int> buffer)
        {
            var ahead = new Vector2(forward.x, forward.z).normalized;
            var way = new Vector2(moved.x, moved.z);
            float tallest = TallestInLaneMm(grid, deck, ahead, lookAheadM, bladeRadiusM, buffer);
            return way.sqrMagnitude > 0.0025f && Vector2.Dot(way.normalized, ahead) < 0.94f
                ? math.max(tallest, TallestInLaneMm(grid, deck, way.normalized, lookAheadM, bladeRadiusM, buffer))
                : tallest;
        }

        /// <summary>
        /// Cells the blade only clips at the edge do not count, here and in the
        /// stress itself (MowerTool): in a mown strip the tall grass next to it
        /// does not hold the limit up.
        /// </summary>
        private static float TallestInLaneMm(PitchGrid grid, Vector3 deck, Vector2 direction, float lookAheadM, float bladeRadiusM,
            List<Vector2Int> buffer)
        {
            Vector3 end = deck + new Vector3(direction.x, 0f, direction.y) * lookAheadM;
            CapsuleCells.Collect(grid, deck, end, bladeRadiusM, buffer);
            var cells = grid.Cells;
            float tallest = 0f;
            for (int i = 0; i < buffer.Count; i++)
            {
                if (CapsuleCells.InLane(grid, buffer[i], deck, direction, bladeRadiusM))
                {
                    tallest = math.max(tallest, cells[grid.IndexOf(buffer[i].x, buffer[i].y)].GrassHeightMm);
                }
            }
            return tallest;
        }
    }
}
