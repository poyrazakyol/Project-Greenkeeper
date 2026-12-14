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
    /// Inspection guarantees (M.4): deterministic, read-only on the grid, and
    /// ORDER-sensitive against the night simulation — which is why the
    /// day-end pipeline runs it as step 0, before PitchDayEndSimulation.
    /// </summary>
    public class InspectionDeterminismTests
    {
        private const string LinerPath = "Assets/_Project/Data/Tool_PushLiner.asset";

        private StadiumDefinitionSO _stadium;
        private PitchGrid _grid;
        private bool[] _mask;
        private LinerTool _liner;
        private IdealLine[] _ideal;
        private LineScoreParams _lineParams;
        private InspectionStandard _s;

        [SetUp]
        public void SetUp()
        {
            _stadium = ScriptableObject.CreateInstance<StadiumDefinitionSO>();
            _grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent);
            PitchGridInitializer.Initialize(_grid, _stadium.ToInitParams());
            _mask = PitchInspection.BuildPitchMask(_grid, _stadium.pitchLengthM, _stadium.pitchWidthM);
            _liner = new LinerTool(AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(LinerPath));

            // A few elements only, to keep the test quick.
            _ideal = LineGeometry.Generate(_stadium.pitchLengthM, _stadium.pitchWidthM, 0.25f)
                .Where(l => l.Type == LineElementType.HalfwayLine || l.Type == LineElementType.CenterCircle)
                .ToArray();
            InspectionTestUtil.PaintAll(_liner, _grid, _ideal, 0.05f);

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

        private InspectionScores Evaluate()
        {
            return PitchInspection.Evaluate(_grid, _mask, _liner.Strokes, _ideal, _lineParams, _s);
        }

        [Test]
        public void SameState_ProducesIdenticalScores()
        {
            InspectionScores a = Evaluate();
            InspectionScores b = Evaluate();

            Assert.That(b.GrassHeight, Is.EqualTo(a.GrassHeight));
            Assert.That(b.Lines, Is.EqualTo(a.Lines));
            Assert.That(b.Moisture, Is.EqualTo(a.Moisture));
            Assert.That(b.Damage, Is.EqualTo(a.Damage));
            Assert.That(b.Total, Is.EqualTo(a.Total));
            Assert.That(b.Grade, Is.EqualTo(a.Grade));
            Assert.That(b.Height.StdDevMm, Is.EqualTo(a.Height.StdDevMm));
            Assert.That(b.Line.MeanFreshPaint, Is.EqualTo(a.Line.MeanFreshPaint));
        }

        [Test]
        public void SameState_ProducesIdenticalReport()
        {
            InspectionScores scores = Evaluate();
            string[][][] pools = { Pool("h"), Pool("l"), Pool("m"), Pool("d") };
            var names = new[] { "Çim boyu", "Çizgiler", "Nem", "Hasar" };

            var a = InspectionFeedback.BuildReport(scores, _s, 3, "Lig", 1, names, pools);
            var b = InspectionFeedback.BuildReport(scores, _s, 3, "Lig", 1, names, pools);

            Assert.That(b.FeedbackLine, Is.EqualTo(a.FeedbackLine));
            Assert.That(b.Grade, Is.EqualTo(a.Grade));
            for (int k = 0; k < a.Items.Length; k++)
            {
                Assert.That(b.Items[k].Score, Is.EqualTo(a.Items[k].Score));
                Assert.That(b.Items[k].Grade, Is.EqualTo(a.Items[k].Grade));
            }
        }

        [Test]
        public void Evaluate_DoesNotMutateTheGrid()
        {
            CellState[] before = _grid.Cells.ToArray();
            Evaluate();
            CellState[] after = _grid.Cells.ToArray();

            Assert.That(after.Length, Is.EqualTo(before.Length));
            for (int i = 0; i < before.Length; i++)
            {
                Assert.That(after[i].GrassHeightMm.value, Is.EqualTo(before[i].GrassHeightMm.value));
                Assert.That(after[i].Moisture, Is.EqualTo(before[i].Moisture));
                Assert.That(after[i].PaintCoverage, Is.EqualTo(before[i].PaintCoverage));
                Assert.That(after[i].Damage, Is.EqualTo(before[i].Damage));
                Assert.That(after[i].Health, Is.EqualTo(before[i].Health));
            }
        }

        /// <summary>
        /// Why the pipeline inspects BEFORE the night: the night simulation
        /// changes what is measured (paint fades, moisture is pulled to the
        /// overnight target, grass grows). Inspecting today's work must see
        /// today's paint at full strength.
        /// </summary>
        [Test]
        public void InspectingAfterTheNight_SeesFadedPaint_SoTheOrderMatters()
        {
            InspectionScores beforeNight = Evaluate();

            var night = new DayEndParams
            {
                BaseGrowthMmPerDay = 1.4f, SeasonMultiplier = 1f, MoistureLowOpt = 40f, MoistureHighOpt = 75f,
                MaxGrassHeightMm = 60f, GrowthJitterFraction = 0.25f, OvernightMoistureTarget = 50f,
                OvernightMoistureLerp = 0.6f, DriedMoistureThreshold = 18f, PaintFadePerDay = 6f
            };
            PitchDayEndSimulation.Run(_grid.Cells, night, 12345u);
            InspectionScores afterNight = Evaluate();

            Assert.That(beforeNight.Line.MeanFreshPaint, Is.EqualTo(100f).Within(1e-3f));
            Assert.That(afterNight.Line.MeanFreshPaint, Is.EqualTo(94f).Within(1e-3f));
            Assert.That(afterNight.Lines, Is.LessThan(beforeNight.Lines));
            Assert.That(afterNight.Height.MeanMm, Is.GreaterThan(beforeNight.Height.MeanMm), "Grass grew overnight.");
        }

        private static string[][] Pool(string tag)
        {
            return new[]
            {
                new[] { tag + "-good-0", tag + "-good-1" },
                new[] { tag + "-ok-0", tag + "-ok-1", tag + "-ok-2" },
                new[] { tag + "-bad-0" }
            };
        }
    }
}
