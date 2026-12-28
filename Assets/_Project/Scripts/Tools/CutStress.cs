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

        /// <summary>Tallest grass (mm) within <paramref name="radiusM"/> of a ground point; 0 outside the grid.</summary>
        public static float TallestMm(PitchGrid grid, Vector3 centre, float radiusM, List<Vector2Int> buffer)
        {
            CapsuleCells.Collect(grid, centre, centre, radiusM, buffer);
            var cells = grid.Cells;
            float tallest = 0f;
            for (int i = 0; i < buffer.Count; i++)
            {
                tallest = math.max(tallest, cells[grid.IndexOf(buffer[i].x, buffer[i].y)].GrassHeightMm);
            }
            return tallest;
        }
    }
}
