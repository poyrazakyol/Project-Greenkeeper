using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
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
    /// Pins the SHIPPED league assets to the M.4 calibration scenarios
    /// (Poyraz, plan review): on the real stadium start state —
    ///   untouched pitch            → D or worse
    ///   fully mowed only           → C or worse
    ///   mowed + all lines fresh    → A or better (moisture in range)
    ///   half mowed                 → height item clearly below fully mowed
    /// and Tier 2 never grades a scenario better than Tier 1. Lines are
    /// painted with the real LinerTool. Mowing writes the cut height directly
    /// (the mower's own write path is covered by MowerToolTests).
    /// </summary>
    public class InspectionCalibrationTests
    {
        private const string StadiumPath = "Assets/_Project/Data/Stadium_Default.asset";
        private const string LineLayoutPath = "Assets/_Project/Data/LineLayout_Default.asset";
        private const string LinerPath = "Assets/_Project/Data/Tool_PushLiner.asset";
        /// <summary>Cut height inside both tiers' bands (T1 25–50, T2 20–35).</summary>
        private const float CutHeightMm = 30f;

        public enum Scenario
        {
            Untouched,
            Mowed,
            MowedLinedWatered,
            HalfMowed
        }

        private static StadiumDefinitionSO _stadium;
        private static LineLayoutSO _layout;
        private static LinerToolDefinitionSO _linerDefinition;
        private static IdealLine[] _ideal;
        private static readonly Dictionary<(Scenario, int), InspectionScores> Cache =
            new Dictionary<(Scenario, int), InspectionScores>();

        [OneTimeSetUp]
        public void LoadAssets()
        {
            _stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumPath);
            _layout = AssetDatabase.LoadAssetAtPath<LineLayoutSO>(LineLayoutPath);
            _linerDefinition = AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(LinerPath);
            Assert.IsNotNull(_stadium);
            Assert.IsNotNull(_layout);
            Assert.IsNotNull(_linerDefinition);
            _ideal = _layout.BuildIdeal();
            Cache.Clear();
        }

        private static LeagueStandardSO League(int tier)
        {
            var league = AssetDatabase.LoadAssetAtPath<LeagueStandardSO>(
                tier == 1 ? StadiumSceneBuilder.LeagueTier1Path : StadiumSceneBuilder.LeagueTier2Path);
            Assert.IsNotNull(league, $"League asset for tier {tier} missing.");
            return league;
        }

        private static InspectionScores Evaluate(Scenario scenario, int tier)
        {
            if (Cache.TryGetValue((scenario, tier), out InspectionScores cached))
            {
                return cached;
            }

            PitchGrid grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent);
            try
            {
                PitchGridInitializer.Initialize(grid, _stadium.ToInitParams());
                var liner = new LinerTool(_linerDefinition);

                if (scenario != Scenario.Untouched)
                {
                    Mow(grid, scenario == Scenario.HalfMowed ? grid.Width / 2 : grid.Width);
                }
                if (scenario == Scenario.MowedLinedWatered)
                {
                    InspectionTestUtil.PaintAll(liner, grid, _ideal, 0.05f);
                    Water(grid, 50);
                }

                bool[] mask = PitchInspection.BuildPitchMask(grid, _stadium.pitchLengthM, _stadium.pitchWidthM);
                InspectionScores scores = PitchInspection.Evaluate(
                    grid, mask, liner.Strokes, _ideal, _layout.ToScoreParams(), League(tier).ToStandard());
                TestContext.WriteLine(
                    $"T{tier} {scenario}: total {scores.Total:0.0} ({InspectionGradeText.ToLabel(scores.Grade)}) | " +
                    $"height {scores.GrassHeight:0.0} (band {scores.Height.Band01:0.000}, ideal {scores.Height.IdealShare01:0.000}, σ {scores.Height.StdDevMm:0.00}) " +
                    $"lines {scores.Lines:0.0} (cov {scores.Line.Coverage:0.000}, dev {scores.Line.AvgDeviationCm:0.00} cm, paint {scores.Line.MeanFreshPaint:0}) " +
                    $"moisture {scores.Moisture:0.0} damage {scores.Damage:0.0}");
                Cache[(scenario, tier)] = scores;
                return scores;
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary>Total for a pitch whose first <paramref name="fraction"/> of columns is mowed (no lines).</summary>
        private static float TotalForMowedFraction(float fraction, int tier) => EvaluateMowedShare(fraction, tier, 0).Total;

        /// <summary>The same with every score; <paramref name="moisture"/> 0 keeps the start state's own moisture.</summary>
        private static InspectionScores EvaluateMowedShare(float fraction, int tier, byte moisture)
        {
            PitchGrid grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent);
            try
            {
                PitchGridInitializer.Initialize(grid, _stadium.ToInitParams());
                bool[] pitch = PitchInspection.BuildPitchMask(grid, _stadium.pitchLengthM, _stadium.pitchWidthM);
                int firstColumn = System.Array.IndexOf(pitch, true) % grid.Width;
                Mow(grid, fraction <= 0f ? 0 : firstColumn + Mathf.RoundToInt((grid.Width - 2 * firstColumn) * fraction));
                if (moisture > 0)
                {
                    Water(grid, moisture);
                }
                bool[] mask = PitchInspection.BuildPitchMask(grid, _stadium.pitchLengthM, _stadium.pitchWidthM);
                return PitchInspection.Evaluate(grid, mask, new List<LineStroke>(), _ideal,
                    _layout.ToScoreParams(), League(tier).ToStandard());
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary>An evenly watered pitch: inside both tiers' target ranges (asserted below).</summary>
        private static void Water(PitchGrid grid, byte moisture)
        {
            var cells = grid.Cells;
            for (int i = 0; i < cells.Length; i++)
            {
                CellState c = cells[i];
                c.Moisture = moisture;
                cells[i] = c;
            }
        }

        /// <summary>Sets every cell in columns [0, columns) to the cut height (what the mower writes).</summary>
        private static void Mow(PitchGrid grid, int columns)
        {
            var cells = grid.Cells;
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < columns; x++)
                {
                    int i = grid.IndexOf(x, y);
                    CellState c = cells[i];
                    if (c.GrassHeightMm > CutHeightMm)
                    {
                        c.GrassHeightMm = (Unity.Mathematics.half)CutHeightMm;
                    }
                    cells[i] = c;
                }
            }
        }

        // --- Tier 1 scenarios ---

        /// <summary>M.10d: a pitch nobody touched fails, on the grass item and in total.</summary>
        [TestCase(1)]
        [TestCase(2)]
        public void Untouched_Fails(int tier)
        {
            InspectionScores s = Evaluate(Scenario.Untouched, tier);
            InspectionStandard std = League(tier).ToStandard();
            Assert.That(PitchInspection.GradeFor(s.GrassHeight, std), Is.EqualTo(InspectionGrade.F), $"grass {s.GrassHeight:0.0}");
            Assert.That(s.Grade, Is.EqualTo(InspectionGrade.F), $"total {s.Total:0.0}");
        }

        /// <summary>
        /// The same with the best luck: rain put every cell in range and the
        /// night left no damage. Nobody passes on the weather alone.
        /// </summary>
        [TestCase(1)]
        [TestCase(2)]
        public void Untouched_AfterPerfectRain_StillFails(int tier)
        {
            InspectionScores s = EvaluateMowedShare(0f, tier, 50);
            Assert.That(s.Moisture, Is.EqualTo(100f).Within(1e-3f), "Precondition: moisture in range.");
            Assert.That(s.Grade, Is.EqualTo(InspectionGrade.F), $"T{tier} total {s.Total:0.0}");
        }

        /// <summary>M.10d floor of the gentler area curve: one fifth of the pitch mowed and nothing else is not a C.</summary>
        [TestCase((byte)0)]  // as the season starts
        [TestCase((byte)50)] // after perfect rain
        public void Tier1_OneFifthMowed_NothingElse_IsBelowC(byte moisture)
        {
            InspectionScores s = EvaluateMowedShare(0.2f, 1, moisture);
            TestContext.WriteLine($"20 % mowed: total {s.Total:0.0}, grass {s.GrassHeight:0.0}, moisture {s.Moisture:0.0}, damage {s.Damage:0.0}");
            Assert.That(s.Grade, Is.GreaterThan(InspectionGrade.C), $"total {s.Total:0.0}");
        }

        [Test]
        public void Tier1_MowedOnly_IsCOrWorse()
        {
            Assert.That(Evaluate(Scenario.Mowed, 1).Grade, Is.GreaterThanOrEqualTo(InspectionGrade.C));
        }

        [Test]
        public void Tier1_MowedLinedWatered_IsAOrBetter()
        {
            InspectionScores s = Evaluate(Scenario.MowedLinedWatered, 1);
            Assert.That(s.Moisture, Is.EqualTo(100f).Within(1e-3f), "Precondition: moisture in range.");
            Assert.That(s.Grade, Is.LessThanOrEqualTo(InspectionGrade.A));
        }

        [Test]
        public void Tier1_HalfMowed_HeightBelowFullyMowed_AtTheAShare()
        {
            // M.8.5 decision 7 (Poyraz): about half of the pitch in the ideal
            // window earns an A. M.10d: tall turf no longer earns band credit, so
            // the curve starts earlier (knee 0.2, full 0.7); half the pitch is
            // still an A and still below fully mowed.
            float half = Evaluate(Scenario.HalfMowed, 1).GrassHeight;
            float full = Evaluate(Scenario.Mowed, 1).GrassHeight;
            Assert.That(half, Is.LessThanOrEqualTo(full - 5f));
            Assert.That(half, Is.GreaterThanOrEqualTo(80f), "half the pitch in the window earns more than the knee credit");
        }

        // --- Progress is monotone (Poyraz review): mowing more never lowers the total ---

        [TestCase(1)]
        [TestCase(2)]
        public void Total_Untouched_LE_HalfMowed_LE_Mowed(int tier)
        {
            float untouched = Evaluate(Scenario.Untouched, tier).Total;
            float half = Evaluate(Scenario.HalfMowed, tier).Total;
            float mowed = Evaluate(Scenario.Mowed, tier).Total;
            Assert.That(untouched, Is.LessThanOrEqualTo(half), $"T{tier}: untouched {untouched:0.0} vs half {half:0.0}");
            Assert.That(half, Is.LessThanOrEqualTo(mowed), $"T{tier}: half {half:0.0} vs mowed {mowed:0.0}");
        }

        /// <summary>Stronger than the three anchors: every 10 % of extra mowing keeps or raises the total.</summary>
        [TestCase(1)]
        [TestCase(2)]
        public void Total_IsNonDecreasing_AsMowedFractionGrows(int tier)
        {
            float previous = float.MinValue;
            for (int step = 0; step <= 10; step++)
            {
                float total = TotalForMowedFraction(step / 10f, tier);
                Assert.That(total, Is.GreaterThanOrEqualTo(previous - 1e-3f),
                    $"T{tier}: mowing {step * 10}% scored {total:0.00}, below {previous:0.00} at {(step - 1) * 10}%");
                previous = total;
            }
        }

        // --- Tier 2 is never kinder ---

        [TestCase(Scenario.Untouched)]
        [TestCase(Scenario.Mowed)]
        [TestCase(Scenario.MowedLinedWatered)]
        [TestCase(Scenario.HalfMowed)]
        public void Tier2_NeverGradesBetterThanTier1(Scenario scenario)
        {
            InspectionScores t1 = Evaluate(scenario, 1);
            InspectionScores t2 = Evaluate(scenario, 2);
            // Enum order is best → worst, so "not better" is >=.
            Assert.That(t2.Grade, Is.GreaterThanOrEqualTo(t1.Grade), $"{scenario}: T1 {t1.Total:0.0}, T2 {t2.Total:0.0}");
            Assert.That(t2.Total, Is.LessThanOrEqualTo(t1.Total + 1e-3f));
        }
    }
}
