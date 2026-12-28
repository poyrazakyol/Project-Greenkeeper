using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Item curves of the pure inspection (M.4) on small synthetic grids:
    /// height band + uniformity, moisture range, damage ratio, line
    /// completeness × smoothness × freshness, weighting and grade thresholds.
    /// </summary>
    public class InspectionScoringTests
    {
        private PitchGrid _grid;
        private bool[] _mask;
        private InspectionStandard _s;

        [SetUp]
        public void SetUp()
        {
            _grid = new PitchGrid(10, 10, 1f, new Vector2(-5f, -5f), Allocator.Persistent);
            _mask = InspectionTestUtil.AllTrue(_grid.CellCount);
            _s = InspectionTestUtil.UnitStandard();
        }

        [TearDown]
        public void TearDown()
        {
            _grid.Dispose();
        }

        // --- Shared curves ---

        [Test]
        public void RangeCellScore_InsideIsOne_EdgeOfToleranceIsZero_Linear()
        {
            Assert.That(PitchInspection.RangeCellScore(25f, 20f, 30f, 10f), Is.EqualTo(1f));
            Assert.That(PitchInspection.RangeCellScore(30f, 20f, 30f, 10f), Is.EqualTo(1f));
            Assert.That(PitchInspection.RangeCellScore(35f, 20f, 30f, 10f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(PitchInspection.RangeCellScore(15f, 20f, 30f, 10f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(PitchInspection.RangeCellScore(40f, 20f, 30f, 10f), Is.EqualTo(0f));
            Assert.That(PitchInspection.RangeCellScore(55f, 20f, 30f, 10f), Is.EqualTo(0f));
        }

        [Test]
        public void Falloff01_FullBelow_ZeroAbove_Linear()
        {
            Assert.That(PitchInspection.Falloff01(0.5f, 1f, 5f), Is.EqualTo(1f));
            Assert.That(PitchInspection.Falloff01(3f, 1f, 5f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(PitchInspection.Falloff01(5f, 1f, 5f), Is.EqualTo(0f));
            Assert.That(PitchInspection.Falloff01(9f, 1f, 5f), Is.EqualTo(0f));
        }

        // --- Grass height ---

        [Test]
        public void Height_FlatInsideBand_Is100()
        {
            InspectionTestUtil.FillAll(_grid, 25f, 50);
            HeightBreakdown h = PitchInspection.MeasureHeight(_grid.Cells, _mask, _s);

            Assert.That(h.Band01, Is.EqualTo(1f));
            Assert.That(h.StdDevMm, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(PitchInspection.HeightScore(h, _s), Is.EqualTo(100f).Within(1e-3f));
        }

        [Test]
        public void Height_FlatAtToleranceEdge_BandZero_IdealWindowEmpty()
        {
            InspectionTestUtil.FillAll(_grid, 40f, 50); // 10 mm over max, tolerance 10
            HeightBreakdown h = PitchInspection.MeasureHeight(_grid.Cells, _mask, _s);

            Assert.That(h.Band01, Is.EqualTo(0f));
            Assert.That(h.IdealShare01, Is.EqualTo(0f));
            Assert.That(h.StdDevMm, Is.EqualTo(0f).Within(1e-4f), "σ is still measured (information only).");
            Assert.That(PitchInspection.HeightScore(h, _s), Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void Height_FlatInBandOutsideIdealWindow_ScoresBandHalfOnly()
        {
            InspectionTestUtil.FillAll(_grid, 30f, 50); // band 20–30 (edge, inside), window 22–28
            HeightBreakdown h = PitchInspection.MeasureHeight(_grid.Cells, _mask, _s);

            Assert.That(h.Band01, Is.EqualTo(1f));
            Assert.That(h.IdealShare01, Is.EqualTo(0f));
            Assert.That(PitchInspection.HeightScore(h, _s), Is.EqualTo(50f).Within(1e-3f), "Band weight 0.5.");
        }

        [Test]
        public void Height_IdealWindowBoundsAreInclusive()
        {
            InspectionTestUtil.FillAll(_grid, 22f, 50);
            Assert.That(PitchInspection.MeasureHeight(_grid.Cells, _mask, _s).IdealShare01, Is.EqualTo(1f));
            InspectionTestUtil.FillAll(_grid, 28f, 50);
            Assert.That(PitchInspection.MeasureHeight(_grid.Cells, _mask, _s).IdealShare01, Is.EqualTo(1f));
        }

        [Test]
        public void Height_HalfShortHalfLong_IdealShareIsHalf()
        {
            InspectionTestUtil.FillAll(_grid, 25f, 50);
            var cells = _grid.Cells;
            for (int i = 0; i < cells.Length / 2; i++)
            {
                CellState c = cells[i];
                c.GrassHeightMm = (Unity.Mathematics.half)45f;
                cells[i] = c;
            }
            HeightBreakdown h = PitchInspection.MeasureHeight(_grid.Cells, _mask, _s);

            Assert.That(h.StdDevMm, Is.EqualTo(10f).Within(1e-3f));
            Assert.That(h.IdealShare01, Is.EqualTo(0.5f).Within(1e-5f), "Only the 25 mm half is in the window.");
            Assert.That(h.Band01, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(PitchInspection.HeightScore(h, _s), Is.EqualTo(50f).Within(1e-3f),
                "A mixed pitch keeps the credit of its in-window half (σ no longer zeroes it).");
        }

        [Test]
        public void Height_MaskedCellsAreIgnored()
        {
            InspectionTestUtil.FillAll(_grid, 25f, 50);
            // Off-pitch margin cells are wildly out of band, but masked out.
            var cells = _grid.Cells;
            for (int x = 0; x < _grid.Width; x++)
            {
                int i = _grid.IndexOf(x, 0);
                CellState c = cells[i];
                c.GrassHeightMm = (Unity.Mathematics.half)60f;
                cells[i] = c;
                _mask[i] = false;
            }
            HeightBreakdown h = PitchInspection.MeasureHeight(_grid.Cells, _mask, _s);

            Assert.That(h.Band01, Is.EqualTo(1f));
            Assert.That(h.StdDevMm, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void PitchMask_ExcludesOffPitchMargin()
        {
            var stadium = ScriptableObject.CreateInstance<StadiumDefinitionSO>();
            PitchGrid grid = PitchGrid.CreateCentered(stadium, Allocator.Temp);
            try
            {
                bool[] mask = PitchInspection.BuildPitchMask(grid, stadium.pitchLengthM, stadium.pitchWidthM);
                Assert.That(mask[grid.IndexOf(grid.Width / 2, grid.Height / 2)], Is.True, "Centre is on the pitch.");
                Assert.That(mask[grid.IndexOf(0, grid.Height / 2)], Is.False, "Grid edge column is margin (106 m grid, 105 m pitch).");
                Assert.That(mask[grid.IndexOf(grid.Width / 2, 0)], Is.False, "Grid edge row is margin (70 m grid, 68 m pitch).");

                int inPitch = 0;
                foreach (bool b in mask)
                {
                    if (b) inPitch++;
                }
                // 210 × 136 cell centres lie inside 105 × 68 m.
                Assert.That(inPitch, Is.EqualTo(210 * 136));
            }
            finally
            {
                grid.Dispose();
                Object.DestroyImmediate(stadium);
            }
        }

        // --- Moisture / damage ---

        [Test]
        public void Moisture_InRange_Is100_OutsideFallsOff()
        {
            InspectionTestUtil.FillAll(_grid, 25f, 50);
            Assert.That(PitchInspection.MeasureMoisture(_grid.Cells, _mask, _s, out _), Is.EqualTo(1f));

            InspectionTestUtil.FillAll(_grid, 25f, 70); // 10 over max, tolerance 20
            Assert.That(PitchInspection.MeasureMoisture(_grid.Cells, _mask, _s, out _), Is.EqualTo(0.5f).Within(1e-5f));

            InspectionTestUtil.FillAll(_grid, 25f, 95); // puddle territory
            Assert.That(PitchInspection.MeasureMoisture(_grid.Cells, _mask, _s, out _), Is.EqualTo(0f));
        }

        [Test]
        public void MoistureCredit_VisibleDryOrFloodedTurf_CostsBeyondTheFreeShare()
        {
            InspectionStandard s = _s;
            s.MoistureKneeShare = 0.6f;
            s.MoistureKneeCredit = 0.6f;
            s.MoistureFullShare = 0.9f;
            s.MoistureVisibleFreeShare = 0.02f;
            s.MoistureVisiblePenalty = 0.5f;
            s.MoistureVisiblePenaltyMax = 0.35f;
            Assert.That(s.MoistureCredit(0.9f, 0f), Is.EqualTo(1f));
            Assert.That(s.MoistureCredit(0.95f, 0.02f), Is.EqualTo(1f), "a few spots pass");
            Assert.That(s.MoistureCredit(0.95f, 0.12f), Is.EqualTo(0.95f).Within(1e-5f));
            Assert.That(s.MoistureCredit(0.6f, 1f), Is.EqualTo(0.25f).Within(1e-5f), "penalty is capped");
            Assert.That(s.MoistureCredit(0f, 1f), Is.EqualTo(0f));
        }

        [Test]
        public void MeasureMoisture_CountsVisiblyDryAndFloodedCells()
        {
            InspectionStandard s = _s;
            s.MoistureVisibleDryBelow = 30f;
            s.MoistureVisibleWetAbove = 85f;
            byte[] values = { 29, 30, 85, 86 };
            var cells = _grid.Cells;
            for (int i = 0; i < cells.Length; i++)
            {
                CellState c = cells[i];
                c.Moisture = values[i % 4];
                cells[i] = c;
            }
            PitchInspection.MeasureMoisture(cells, _mask, s, out float visible);
            Assert.That(visible, Is.EqualTo(0.5f).Within(0.02f));
        }

        [Test]
        public void Damage_RatioAboveThreshold_ScalesToZero()
        {
            InspectionTestUtil.FillAll(_grid, 25f, 50, damage: 0);
            Assert.That(PitchInspection.MeasureDamagedRatio(_grid.Cells, _mask, _s), Is.EqualTo(0f));
            Assert.That(PitchInspection.DamageScore(0f, _s), Is.EqualTo(100f));

            // 25 of 100 cells damaged at exactly the threshold do NOT count; above it they do.
            var cells = _grid.Cells;
            for (int i = 0; i < 25; i++)
            {
                CellState c = cells[i];
                c.Damage = (byte)_s.DamageCellThreshold;
                cells[i] = c;
            }
            Assert.That(PitchInspection.MeasureDamagedRatio(_grid.Cells, _mask, _s), Is.EqualTo(0f));
            for (int i = 0; i < 25; i++)
            {
                CellState c = cells[i];
                c.Damage = 90;
                cells[i] = c;
            }
            float ratio = PitchInspection.MeasureDamagedRatio(_grid.Cells, _mask, _s);
            Assert.That(ratio, Is.EqualTo(0.25f).Within(1e-5f));
            Assert.That(PitchInspection.DamageScore(ratio, _s), Is.EqualTo(50f).Within(1e-3f), "Zero at 0.5 ratio.");
        }

        // --- Lines ---

        [Test]
        public void Lines_NoPaint_IsZero_EvenWithZeroDeviation()
        {
            // An empty stroke record reports 0 coverage AND 0 cm deviation.
            Assert.That(PitchInspection.LineScore(0f, 0f, 0f, _s), Is.EqualTo(0f));
        }

        [Test]
        public void Lines_FullFreshSmooth_Is100()
        {
            Assert.That(PitchInspection.LineScore(1f, 0.5f, 100f, _s), Is.EqualTo(100f).Within(1e-3f));
        }

        [Test]
        public void Lines_DeviationFallsOffBetweenMaxAndZero()
        {
            // max 2 cm, zero 10 cm → 6 cm is halfway.
            Assert.That(PitchInspection.LineScore(1f, 6f, 100f, _s), Is.EqualTo(50f).Within(1e-3f));
            Assert.That(PitchInspection.LineScore(1f, 12f, 100f, _s), Is.EqualTo(0f));
        }

        [Test]
        public void Lines_FadedPaint_ScalesByFreshness()
        {
            Assert.That(PitchInspection.LineScore(1f, 0f, 70f, _s), Is.EqualTo(70f).Within(1e-3f));
        }

        [Test]
        public void Lines_CoverageCreditCapsAtFullCredit()
        {
            InspectionStandard s = _s;
            s.LineCoverageFullCredit = 0.8f;
            Assert.That(PitchInspection.LineScore(0.8f, 0f, 100f, s), Is.EqualTo(100f).Within(1e-3f));
            Assert.That(PitchInspection.LineScore(0.4f, 0f, 100f, s), Is.EqualTo(50f).Within(1e-3f));
        }

        [Test]
        public void MeanPaintAt_ReadsCpuPaintUnderSamples()
        {
            InspectionTestUtil.FillAll(_grid, 25f, 50, paint: 80);
            var samples = new List<Vector2> { new Vector2(0.2f, 0.2f), new Vector2(-3.5f, 2.5f) };
            Assert.That(PitchInspection.MeanPaintAt(_grid, samples), Is.EqualTo(80f).Within(1e-4f));
            Assert.That(PitchInspection.MeanPaintAt(_grid, new List<Vector2>()), Is.EqualTo(0f));
        }

        // --- Combine + grades ---

        [Test]
        public void Combine_NormalizesWeights()
        {
            var scores = new InspectionScores { GrassHeight = 100f, Lines = 0f, Moisture = 100f, Damage = 100f };
            InspectionStandard s = _s;
            s.WeightGrassHeight = 2f;
            s.WeightLines = 2f;
            s.WeightMoisture = 0f;
            s.WeightDamage = 0f;
            Assert.That(PitchInspection.Combine(scores, s), Is.EqualTo(50f).Within(1e-4f));

            s.WeightGrassHeight = s.WeightLines = s.WeightMoisture = s.WeightDamage = 0f;
            Assert.That(PitchInspection.Combine(scores, s), Is.EqualTo(0f), "All-zero weights → 0, not NaN.");
        }

        [TestCase(100f, InspectionGrade.APlus)]
        [TestCase(95f, InspectionGrade.APlus)]
        [TestCase(94.99f, InspectionGrade.A)]
        [TestCase(88f, InspectionGrade.A)]
        [TestCase(87.99f, InspectionGrade.B)]
        [TestCase(75f, InspectionGrade.B)]
        [TestCase(74.99f, InspectionGrade.C)]
        [TestCase(60f, InspectionGrade.C)]
        [TestCase(59.99f, InspectionGrade.D)]
        [TestCase(45f, InspectionGrade.D)]
        [TestCase(44.99f, InspectionGrade.F)]
        [TestCase(0f, InspectionGrade.F)]
        public void GradeFor_Thresholds(float score, InspectionGrade expected)
        {
            Assert.That(PitchInspection.GradeFor(score, _s), Is.EqualTo(expected));
        }

        [Test]
        public void GradeLabels()
        {
            Assert.That(InspectionGradeText.ToLabel(InspectionGrade.APlus), Is.EqualTo("A+"));
            Assert.That(InspectionGradeText.ToLabel(InspectionGrade.F), Is.EqualTo("F"));
        }
    }
}
