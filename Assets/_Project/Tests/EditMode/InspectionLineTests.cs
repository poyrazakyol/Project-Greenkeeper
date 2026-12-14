using System.Collections.Generic;
using System.Linq;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Line item end-to-end through the REAL liner write path (M.4 review
    /// item 2): LinerTool paints CPU PaintCoverage and records the stroke;
    /// the inspection reads both. No hand-filled paint values.
    /// </summary>
    public class InspectionLineTests
    {
        private const string LinerPath = "Assets/_Project/Data/Tool_PushLiner.asset";

        private StadiumDefinitionSO _stadium;
        private PitchGrid _grid;
        private bool[] _mask;
        private LinerTool _liner;
        private IdealLine[] _halfway;
        private LineScoreParams _lineParams;
        private InspectionStandard _s;

        [SetUp]
        public void SetUp()
        {
            _stadium = ScriptableObject.CreateInstance<StadiumDefinitionSO>();
            _grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent);
            _mask = PitchInspection.BuildPitchMask(_grid, _stadium.pitchLengthM, _stadium.pitchWidthM);

            var linerDefinition = AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(LinerPath);
            Assert.IsNotNull(linerDefinition, "Shipped liner definition missing.");
            _liner = new LinerTool(linerDefinition);

            _halfway = LineGeometry.Generate(_stadium.pitchLengthM, _stadium.pitchWidthM, 0.25f)
                .Where(l => l.Type == LineElementType.HalfwayLine).ToArray();
            Assert.That(_halfway.Length, Is.EqualTo(1));

            _lineParams = new LineScoreParams
            {
                MaxAssociationM = 1f,
                CoverageThresholdM = 0.15f,
                CoverageSampleSpacingM = 0.25f
            };
            _s = InspectionTestUtil.UnitStandard();
        }

        [TearDown]
        public void TearDown()
        {
            _grid.Dispose();
            Object.DestroyImmediate(_stadium);
        }

        [Test]
        public void Liner_WritesCpuPaintCoverage_UnderThePaintedIdeal()
        {
            InspectionTestUtil.PaintAlong(_liner, _grid, _halfway[0].Polyline, 0.05f);

            byte strength = (byte)_liner.LinerDefinition.paintStrength;
            foreach (Vector2 p in _halfway[0].Polyline)
            {
                Assert.That(_grid.TryWorldToCell(new Vector3(p.x, 0f, p.y), out int x, out int y), Is.True);
                Assert.That(_grid.Cells[_grid.IndexOf(x, y)].PaintCoverage, Is.EqualTo(strength),
                    $"Cell under ideal point {p} must carry the liner's paint.");
            }
            Assert.That(_liner.Strokes.Count, Is.EqualTo(1));
        }

        [Test]
        public void FreshLinerStroke_OnTheIdeal_ScoresNearFull()
        {
            InspectionTestUtil.PaintAlong(_liner, _grid, _halfway[0].Polyline, 0.05f);

            var covered = new List<Vector2>();
            LineScoreReport report = LineSmoothnessScorer.Score(_liner.Strokes, _halfway, _lineParams, covered);
            float meanPaint = PitchInspection.MeanPaintAt(_grid, covered);
            float score = PitchInspection.LineScore(report.OverallCoverage, report.OverallAvgDeviationCm, meanPaint, _s);

            Assert.That(report.OverallCoverage, Is.GreaterThan(0.98f));
            Assert.That(meanPaint, Is.EqualTo(_liner.LinerDefinition.paintStrength).Within(0.01f));
            Assert.That(score, Is.GreaterThan(98f));
        }

        [Test]
        public void SameStroke_AfterNightsOfFade_LosesFreshness()
        {
            InspectionTestUtil.PaintAlong(_liner, _grid, _halfway[0].Polyline, 0.05f);
            float fresh = Score();

            // Three real nights (paint fade 6/day in the shipped profile; use
            // the same rate here) — the stroke record is untouched.
            var night = new DayEndParams
            {
                BaseGrowthMmPerDay = 0f, SeasonMultiplier = 1f, MoistureLowOpt = 40f, MoistureHighOpt = 75f,
                MaxGrassHeightMm = 60f, OvernightMoistureTarget = 50f, OvernightMoistureLerp = 0f,
                DriedMoistureThreshold = 18f, PaintFadePerDay = 6f
            };
            for (uint d = 1; d <= 3; d++)
            {
                PitchDayEndSimulation.Run(_grid.Cells, night, d);
            }
            float faded = Score();

            Assert.That(faded, Is.LessThan(fresh));
            Assert.That(faded, Is.EqualTo(fresh * 0.82f).Within(1f), "100 → 82 paint with a 100 full-credit threshold.");
        }

        [Test]
        public void Scorer_CoveredSamplesOut_MatchesCoverage()
        {
            // Paint only the first half of the halfway line.
            Vector2[] poly = _halfway[0].Polyline;
            Vector2[] firstHalf = poly.Take(poly.Length / 2).ToArray();
            InspectionTestUtil.PaintAlong(_liner, _grid, firstHalf, 0.05f);

            var covered = new List<Vector2>();
            LineScoreReport withOut = LineSmoothnessScorer.Score(_liner.Strokes, _halfway, _lineParams, covered);
            LineScoreReport without = LineSmoothnessScorer.Score(_liner.Strokes, _halfway, _lineParams);

            Assert.That(withOut.OverallCoverage, Is.EqualTo(without.OverallCoverage), "Optional output must not change the score.");
            Assert.That(withOut.OverallCoverage, Is.InRange(0.4f, 0.6f));
            Assert.That(covered.Count, Is.GreaterThan(0));
            // Every covered sample lies on the painted half.
            float minY = firstHalf.Min(p => p.y) - 0.3f;
            float maxY = firstHalf.Max(p => p.y) + 0.3f;
            Assert.That(covered.All(c => c.y >= minY && c.y <= maxY), Is.True);
        }

        private float Score()
        {
            var covered = new List<Vector2>();
            LineScoreReport report = LineSmoothnessScorer.Score(_liner.Strokes, _halfway, _lineParams, covered);
            return PitchInspection.LineScore(report.OverallCoverage, report.OverallAvgDeviationCm,
                PitchInspection.MeanPaintAt(_grid, covered), _s);
        }
    }
}
