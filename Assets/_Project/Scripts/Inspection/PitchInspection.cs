using System;
using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Pitch;
using Unity.Collections;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    public struct HeightBreakdown
    {
        /// <summary>Mean per-cell band score, 0–1 (the band share).</summary>
        public float Band01;
        /// <summary>M.8.5a: share of cells inside the league's ideal window, 0–1.</summary>
        public float IdealShare01;
        /// <summary>M.8.5a: band share through the league's area curve, 0–1.</summary>
        public float BandCredit01;
        /// <summary>M.8.5a: ideal-window share through the area curve, 0–1.</summary>
        public float IdealCredit01;
        /// <summary>Information only since M.8.5a (no longer scored).</summary>
        public float MeanMm;
        public float StdDevMm;
    }

    public struct LineBreakdown
    {
        public float Coverage;
        public float AvgDeviationCm;
        /// <summary>Mean PaintCoverage (0–100) under the covered ideal samples.</summary>
        public float MeanFreshPaint;
        public float Coverage01;
        public float Smoothness01;
        public float Freshness01;
    }

    /// <summary>Everything the pure inspection computes from one pitch state.</summary>
    public struct InspectionScores
    {
        public float GrassHeight;
        public float Lines;
        public float Moisture;
        public float Damage;
        public float Total;
        public InspectionGrade Grade;

        public HeightBreakdown Height;
        public LineBreakdown Line;
        /// <summary>Moisture share: mean per-cell range score, 0–1.</summary>
        public float MoistureInRange01;
        /// <summary>M.10d: share of the pitch that looks dry or stands under water, 0–1.</summary>
        public float MoistureVisible01;
        /// <summary>Moisture share through its curve minus the visible dry / flooded part, 0–1.</summary>
        public float MoistureCredit01;
        public float DamagedRatio;

        public float Get(InspectionItemKind kind)
        {
            switch (kind)
            {
                case InspectionItemKind.GrassHeight: return GrassHeight;
                case InspectionItemKind.Lines: return Lines;
                case InspectionItemKind.Moisture: return Moisture;
                default: return Damage;
            }
        }
    }

    /// <summary>
    /// Pure, deterministic pitch inspection (TDD §6.2, M.4 narrowed slice).
    /// Reads ONLY the CPU PitchGrid and the recorded line strokes — never a
    /// GPU texture (TDD §3.1). Never writes the grid. No scene, no
    /// MonoBehaviour, no randomness: the same grid + strokes + standard
    /// always produce the identical result (EditMode tested).
    ///
    /// 📌 Every grid item reads the whole in-pitch area (not seeded N-point
    /// samples, TDD §6.2); league strictness comes from the tolerances.
    /// </summary>
    public static class PitchInspection
    {
        public const int ItemCount = 4;

        /// <summary>
        /// In-pitch cell mask: a cell is inspected when its center lies inside
        /// the pitch rectangle (centered on the world origin). The grid's
        /// off-pitch margin around the lines is excluded.
        /// </summary>
        public static bool[] BuildPitchMask(PitchGrid grid, float pitchLengthM, float pitchWidthM)
        {
            var mask = new bool[grid.CellCount];
            float halfLength = pitchLengthM * 0.5f;
            float halfWidth = pitchWidthM * 0.5f;
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    Vector3 c = grid.CellToWorldCenter(x, y);
                    mask[grid.IndexOf(x, y)] = Mathf.Abs(c.x) <= halfLength && Mathf.Abs(c.z) <= halfWidth;
                }
            }
            return mask;
        }

        /// <summary>
        /// Full evaluation. <paramref name="coveredSamplesBuffer"/> is an
        /// optional reusable scratch list (avoids an allocation per call).
        /// </summary>
        public static InspectionScores Evaluate(
            PitchGrid grid, bool[] pitchMask,
            IReadOnlyList<LineStroke> strokes, IReadOnlyList<IdealLine> ideal, in LineScoreParams lineParams,
            in InspectionStandard s, List<Vector2> coveredSamplesBuffer = null)
        {
            NativeArray<CellState> cells = grid.Cells;
            var scores = new InspectionScores();

            scores.Height = MeasureHeight(cells, pitchMask, s);
            scores.GrassHeight = HeightScore(scores.Height, s);

            List<Vector2> covered = coveredSamplesBuffer ?? new List<Vector2>();
            LineScoreReport lineReport = LineSmoothnessScorer.Score(strokes, ideal, lineParams, covered);
            float meanPaint = MeanPaintAt(grid, covered);
            scores.Line = LineBreakdownFor(lineReport.OverallCoverage, lineReport.OverallAvgDeviationCm, meanPaint, s);
            scores.Lines = 100f * scores.Line.Coverage01 * scores.Line.Smoothness01 * scores.Line.Freshness01;

            scores.MoistureInRange01 = MeasureMoisture(cells, pitchMask, s, out scores.MoistureVisible01);
            scores.MoistureCredit01 = s.MoistureCredit(scores.MoistureInRange01, scores.MoistureVisible01);
            scores.Moisture = 100f * scores.MoistureCredit01;

            scores.DamagedRatio = MeasureDamagedRatio(cells, pitchMask, s);
            scores.Damage = DamageScore(scores.DamagedRatio, s);

            scores.Total = Combine(scores, s);
            scores.Grade = GradeFor(scores.Total, s);
            return scores;
        }

        // ---------------------------------------------------------------
        // Grass height
        // ---------------------------------------------------------------

        public static HeightBreakdown MeasureHeight(NativeArray<CellState> cells, bool[] mask, in InspectionStandard s)
        {
            double bandSum = 0.0;
            int idealCount = 0;
            double sum = 0.0;
            double sumSq = 0.0;
            int count = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                if (!mask[i])
                {
                    continue;
                }
                float h = cells[i].GrassHeightMm;
                bandSum += RangeCellScore(h, s.HeightMinMm, s.HeightMaxMm, s.HeightToleranceMm);
                if (h >= s.IdealHeightMinMm && h <= s.IdealHeightMaxMm)
                {
                    idealCount++;
                }
                sum += h;
                sumSq += (double)h * h;
                count++;
            }

            var result = new HeightBreakdown();
            if (count == 0)
            {
                return result;
            }
            double mean = sum / count;
            double variance = Math.Max(0.0, sumSq / count - mean * mean);
            result.Band01 = (float)(bandSum / count);
            result.IdealShare01 = idealCount / (float)count;
            result.BandCredit01 = s.AreaCredit(result.Band01);
            result.IdealCredit01 = s.AreaCredit(result.IdealShare01);
            result.MeanMm = (float)mean;
            result.StdDevMm = (float)Math.Sqrt(variance);
            return result;
        }

        public static float HeightScore(in HeightBreakdown h, in InspectionStandard s)
        {
            float w = Mathf.Clamp01(s.HeightBandWeight);
            // M.8.5a: band share + ideal-window share, each through the league's
            // monotone area curve (📌 TDD §6.2: the σ uniformity term is gone —
            // with an 8-minute day the whole pitch is never mowed at once, and
            // σ only paid out on a fully mowed pitch). Mowing more cells into
            // the band/window can never lower either share.
            return 100f * (w * h.BandCredit01 + (1f - w) * h.IdealCredit01);
        }

        // ---------------------------------------------------------------
        // Lines
        // ---------------------------------------------------------------

        public static LineBreakdown LineBreakdownFor(float coverage, float avgDeviationCm, float meanFreshPaint,
            in InspectionStandard s)
        {
            return new LineBreakdown
            {
                Coverage = coverage,
                AvgDeviationCm = avgDeviationCm,
                MeanFreshPaint = meanFreshPaint,
                Coverage01 = s.LineCoverageFullCredit > 0f ? Mathf.Clamp01(coverage / s.LineCoverageFullCredit) : 1f,
                Smoothness01 = Falloff01(avgDeviationCm, s.LineDeviationMaxCm, s.LineDeviationZeroCm),
                Freshness01 = s.LineFreshPaintFullCredit > 0f ? Mathf.Clamp01(meanFreshPaint / s.LineFreshPaintFullCredit) : 1f
            };
        }

        /// <summary>
        /// Line item 0–100 = completeness × smoothness × freshness. Multiplied
        /// on purpose: with no paint the coverage term is 0, so the "0 cm
        /// average deviation" of an empty stroke record earns nothing.
        /// </summary>
        public static float LineScore(float coverage, float avgDeviationCm, float meanFreshPaint, in InspectionStandard s)
        {
            LineBreakdown b = LineBreakdownFor(coverage, avgDeviationCm, meanFreshPaint, s);
            return 100f * b.Coverage01 * b.Smoothness01 * b.Freshness01;
        }

        /// <summary>
        /// Mean CPU PaintCoverage (0–100) of the cells under the given world
        /// XZ samples. 0 when there are no samples (nothing painted).
        /// </summary>
        public static float MeanPaintAt(PitchGrid grid, IReadOnlyList<Vector2> worldSamples)
        {
            NativeArray<CellState> cells = grid.Cells;
            long sum = 0;
            int count = 0;
            for (int i = 0; i < worldSamples.Count; i++)
            {
                Vector2 p = worldSamples[i];
                if (grid.TryWorldToCell(new Vector3(p.x, 0f, p.y), out int x, out int y))
                {
                    sum += cells[grid.IndexOf(x, y)].PaintCoverage;
                    count++;
                }
            }
            return count > 0 ? sum / (float)count : 0f;
        }

        // ---------------------------------------------------------------
        // Moisture / damage
        // ---------------------------------------------------------------

        /// <summary>
        /// Mean per-cell range score; <paramref name="visibleShare"/> is the
        /// share of the pitch a visitor sees as dry or under water (M.10d).
        /// </summary>
        public static float MeasureMoisture(NativeArray<CellState> cells, bool[] mask, in InspectionStandard s,
            out float visibleShare)
        {
            double sum = 0.0;
            int visible = 0;
            int count = 0;
            float wetAbove = s.MoistureVisibleWetAbove > 0f ? s.MoistureVisibleWetAbove : 100f;
            for (int i = 0; i < cells.Length; i++)
            {
                if (!mask[i])
                {
                    continue;
                }
                int m = cells[i].Moisture;
                sum += RangeCellScore(m, s.MoistureMin, s.MoistureMax, s.MoistureTolerance);
                if (m < s.MoistureVisibleDryBelow || m > wetAbove)
                {
                    visible++;
                }
                count++;
            }
            visibleShare = count > 0 ? visible / (float)count : 0f;
            return count > 0 ? (float)(sum / count) : 0f;
        }

        /// <summary>Damaged share of the pitch; turf stressed by a deep cut counts in part (M.10d).</summary>
        public static float MeasureDamagedRatio(NativeArray<CellState> cells, bool[] mask, in InspectionStandard s)
        {
            int damaged = 0;
            int stressed = 0;
            int count = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                if (!mask[i])
                {
                    continue;
                }
                CellState cell = cells[i];
                if (cell.Damage > s.DamageCellThreshold)
                {
                    damaged++;
                }
                else if (cell.Health < s.StressedHealthBelow)
                {
                    stressed++;
                }
                count++;
            }
            return count > 0 ? (damaged + stressed * s.StressedCellWeight) / count : 0f;
        }

        public static float DamageScore(float damagedRatio, in InspectionStandard s)
        {
            return s.DamagedRatioForZero > 0f
                ? 100f * Mathf.Clamp01(1f - damagedRatio / s.DamagedRatioForZero)
                : (damagedRatio > 0f ? 0f : 100f);
        }

        // ---------------------------------------------------------------
        // Combine + grade
        // ---------------------------------------------------------------

        /// <summary>Weighted total, weights normalized (all-zero weights → 0).</summary>
        public static float Combine(in InspectionScores scores, in InspectionStandard s)
        {
            float weightSum = 0f;
            float total = 0f;
            for (int k = 0; k < ItemCount; k++)
            {
                var kind = (InspectionItemKind)k;
                float w = Mathf.Max(0f, s.Weight(kind));
                weightSum += w;
                total += w * scores.Get(kind);
            }
            return weightSum > 0f ? total / weightSum : 0f;
        }

        public static InspectionGrade GradeFor(float score, in InspectionStandard s)
        {
            if (score >= s.GradeAPlus) return InspectionGrade.APlus;
            if (score >= s.GradeA) return InspectionGrade.A;
            if (score >= s.GradeB) return InspectionGrade.B;
            if (score >= s.GradeC) return InspectionGrade.C;
            if (score >= s.GradeD) return InspectionGrade.D;
            return InspectionGrade.F;
        }

        // ---------------------------------------------------------------
        // Shared curves
        // ---------------------------------------------------------------

        /// <summary>1 inside [min, max]; linear to 0 at <paramref name="tolerance"/> outside.</summary>
        public static float RangeCellScore(float value, float min, float max, float tolerance)
        {
            float outside = value < min ? min - value : (value > max ? value - max : 0f);
            if (outside <= 0f)
            {
                return 1f;
            }
            return tolerance > 0f ? Mathf.Clamp01(1f - outside / tolerance) : 0f;
        }

        /// <summary>1 at/below <paramref name="full"/>, linear to 0 at <paramref name="zero"/>.</summary>
        public static float Falloff01(float value, float full, float zero)
        {
            if (value <= full)
            {
                return 1f;
            }
            if (zero <= full)
            {
                return 0f;
            }
            return Mathf.Clamp01(1f - (value - full) / (zero - full));
        }
    }
}
