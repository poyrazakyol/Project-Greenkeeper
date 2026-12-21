using System.Collections.Generic;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Shared helpers for the M.4 inspection tests: a reference standard for
    /// synthetic-grid unit tests, and a driver that paints ideal lines with
    /// the REAL LinerTool write path (CPU PaintCoverage + stroke record).
    /// </summary>
    internal static class InspectionTestUtil
    {
        /// <summary>Round numbers chosen for hand-checkable unit tests (not the shipped assets).</summary>
        public static InspectionStandard UnitStandard()
        {
            return new InspectionStandard
            {
                HeightMinMm = 20f,
                HeightMaxMm = 30f,
                HeightToleranceMm = 10f,
                IdealHeightMinMm = 22f,
                IdealHeightMaxMm = 28f,
                HeightBandWeight = 0.5f,
                // Area curve left at 0 = identity (credit = share): hand-checkable.
                LineDeviationMaxCm = 2f,
                LineDeviationZeroCm = 10f,
                LineCoverageFullCredit = 1f,
                LineFreshPaintFullCredit = 100f,
                MoistureMin = 40f,
                MoistureMax = 60f,
                MoistureTolerance = 20f,
                DamageCellThreshold = 50,
                DamagedRatioForZero = 0.5f,
                WeightGrassHeight = 1f,
                WeightLines = 1f,
                WeightMoisture = 1f,
                WeightDamage = 1f,
                GradeAPlus = 95f,
                GradeA = 88f,
                GradeB = 75f,
                GradeC = 60f,
                GradeD = 45f
            };
        }

        public static bool[] AllTrue(int count)
        {
            var mask = new bool[count];
            for (int i = 0; i < count; i++)
            {
                mask[i] = true;
            }
            return mask;
        }

        public static void FillAll(PitchGrid grid, float heightMm, byte moisture, byte damage = 0, byte paint = 0)
        {
            var cells = grid.Cells;
            for (int i = 0; i < cells.Length; i++)
            {
                CellState c = cells[i];
                c.GrassHeightMm = (Unity.Mathematics.half)heightMm;
                c.Moisture = moisture;
                c.Damage = damage;
                c.PaintCoverage = paint;
                cells[i] = c;
            }
        }

        /// <summary>
        /// Walks the liner cart exactly along <paramref name="polyline"/> in
        /// <paramref name="stepM"/> steps as one held stroke: the player is
        /// placed forwardOffset behind the cart, facing along the segment, so
        /// the tool's own cart math lands on the ideal line.
        /// </summary>
        public static void PaintAlong(LinerTool liner, PitchGrid grid, Vector2[] polyline, float stepM)
        {
            float offset = liner.LinerDefinition.forwardOffsetM;
            Vector3 forward = Vector3.forward;
            Vector3 player = Vector3.zero;

            if (polyline.Length == 1)
            {
                player = new Vector3(polyline[0].x, 0f, polyline[0].y) - forward * offset;
                liner.OnUseHeld(Context(player, forward, grid), 0.016f);
            }
            for (int i = 0; i < polyline.Length - 1; i++)
            {
                Vector2 a = polyline[i];
                Vector2 b = polyline[i + 1];
                float length = Vector2.Distance(a, b);
                if (length < 1e-5f)
                {
                    continue;
                }
                Vector2 dir = (b - a) / length;
                forward = new Vector3(dir.x, 0f, dir.y);
                int steps = Mathf.Max(1, Mathf.CeilToInt(length / stepM));
                for (int s = 0; s <= steps; s++)
                {
                    Vector2 cart = Vector2.Lerp(a, b, s / (float)steps);
                    player = new Vector3(cart.x, 0f, cart.y) - forward * offset;
                    liner.OnUseHeld(Context(player, forward, grid), 0.016f);
                }
            }
            liner.OnUseReleased(Context(player, forward, grid));
        }

        public static void PaintAll(LinerTool liner, PitchGrid grid, IReadOnlyList<IdealLine> ideal, float stepM)
        {
            for (int e = 0; e < ideal.Count; e++)
            {
                PaintAlong(liner, grid, ideal[e].Polyline, stepM);
            }
        }

        private static ToolContext Context(Vector3 player, Vector3 forward, PitchGrid grid)
        {
            return new ToolContext(player, forward, new Ray(player + Vector3.up, forward), grid, _ => { });
        }
    }
}
