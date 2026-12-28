using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using Greenkeeper.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.10b tool readout: limits come from the league, shares are the report
    /// card's own numbers, and the running line tracker equals the scorer.
    /// </summary>
    public class ToolReadoutTests
    {
        private static LeagueStandardSO League(string path) => AssetDatabase.LoadAssetAtPath<LeagueStandardSO>(path);

        [TestCase(29f, AimState.Low, 29)]
        [TestCase(29.6f, AimState.Low, 29)]
        [TestCase(30f, AimState.Ideal, 30)]
        [TestCase(85f, AimState.Ideal, 85)]
        [TestCase(85.2f, AimState.High, 86)]
        public void State_IncludesTheLimits_AndTheNumberAgrees(float value, AimState expected, int shown)
        {
            AimState state = ToolReadoutRules.StateFor(value, 30f, 85f);
            Assert.That(state, Is.EqualTo(expected));
            Assert.That(ToolReadoutRules.ShownValue(value, state), Is.EqualTo(shown));
        }

        [TestCase(0, AimState.Ideal)]
        [TestCase(40, AimState.Ideal)]
        [TestCase(41, AimState.Low)]
        [TestCase(50, AimState.Low)]
        [TestCase(51, AimState.High)]
        public void DamageState_SoundDamagedBald(int damage, AimState expected)
        {
            Assert.That(ToolReadoutRules.DamageState(damage, 50, 40), Is.EqualTo(expected));
        }

        [TestCase(StadiumSceneBuilder.LeagueTier1Path)]
        [TestCase(StadiumSceneBuilder.LeagueTier2Path)]
        public void HudShares_EqualTheReportCard(string leaguePath)
        {
            var stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumSceneBuilder.StadiumDefinitionPath);
            var layout = AssetDatabase.LoadAssetAtPath<LineLayoutSO>(StadiumSceneBuilder.LineLayoutPath);
            InspectionStandard s = League(leaguePath).ToStandard();
            using (PitchGrid grid = PitchGrid.CreateCentered(stadium))
            {
                var random = new System.Random(5);
                var cells = grid.Cells;
                for (int i = 0; i < cells.Length; i++)
                {
                    CellState c = cells[i];
                    c.GrassHeightMm = (Unity.Mathematics.half)(20f + (float)random.NextDouble() * 25f);
                    c.Moisture = (byte)random.Next(10, 100);
                    c.Damage = (byte)(random.Next(20) == 0 ? 70 : 0);
                    c.PaintCoverage = (byte)random.Next(0, 101);
                    cells[i] = c;
                }
                bool[] mask = PitchInspection.BuildPitchMask(grid, stadium.pitchLengthM, stadium.pitchWidthM);
                IdealLine[] ideal = layout.BuildIdeal();
                List<LineStroke> strokes = Strokes(ideal, 3);
                InspectionScores card = PitchInspection.Evaluate(grid, mask, strokes, ideal, layout.ToScoreParams(), s);

                AreaMeasure height = ToolReadoutRules.Height(cells, mask, s);
                Assert.That(height.Share01, Is.EqualTo(card.Height.IdealShare01));
                Assert.That(height.CardScore, Is.EqualTo(card.GrassHeight));
                AreaMeasure moisture = ToolReadoutRules.Moisture(cells, mask, s);
                Assert.That(moisture.Share01, Is.EqualTo(card.MoistureInRange01), "tolerant share, like the card");
                Assert.That(moisture.CardScore, Is.EqualTo(card.Moisture));
                AreaMeasure damage = ToolReadoutRules.Damage(cells, mask, s);
                Assert.That(damage.Share01, Is.EqualTo(1f - card.DamagedRatio));
                Assert.That(damage.CardScore, Is.EqualTo(card.Damage));
                AreaMeasure lines = ToolReadoutRules.Lines(grid, new LineCoverageTracker(ideal, layout.ToScoreParams()), strokes, s);
                Assert.That(lines.Share01, Is.EqualTo(card.Line.Coverage));
                Assert.That(lines.CardScore, Is.EqualTo(card.Lines));
                InspectionReport report = InspectionFeedback.BuildReport(card, s, 1, "", 1, null, null);
                foreach ((InspectionItemKind kind, AreaMeasure m) in new[]
                {
                    (InspectionItemKind.GrassHeight, height), (InspectionItemKind.Moisture, moisture),
                    (InspectionItemKind.Damage, damage), (InspectionItemKind.Lines, lines)
                })
                {
                    InspectionItemResult item = System.Array.Find(report.Items, i => i.Kind == kind);
                    Assert.That(PitchInspection.GradeFor(m.CardScore, s), Is.EqualTo(item.Grade), kind + " letter");
                    Assert.That(m.CardPoints.ToString(), Is.EqualTo(InspectionGradeText.Points(item.Score).ToString()), "the card's number");
                }
            }
        }

        [Test]
        public void LineTracker_EqualsTheScorer_WhilePainting_AndAfterAClear()
        {
            IdealLine[] ideal = LineGeometry.Generate(105f, 68f, 0.25f);
            var p = new LineScoreParams { MaxAssociationM = 1f, CoverageThresholdM = 0.15f, CoverageSampleSpacingM = 0.25f };
            var tracker = new LineCoverageTracker(ideal, p);
            var record = new List<LineStroke>();
            foreach (LineStroke full in Strokes(ideal, 11))
            {
                var growing = new LineStroke();
                record.Add(growing);
                for (int half = 0; half < 2; half++)
                {
                    int from = half * full.Points.Count / 2;
                    int to = (half + 1) * full.Points.Count / 2;
                    growing.Points.AddRange(full.Points.GetRange(from, to - from));
                    tracker.Sync(record);
                }
            }
            AssertSame(tracker, record, ideal, p);
            Assert.That(tracker.Coverage, Is.InRange(0.05f, 0.95f), "precondition: partly painted");

            // Loading a save swaps the whole record.
            List<LineStroke> other = Strokes(ideal, 23);
            tracker.Sync(other);
            AssertSame(tracker, other, ideal, p);
            tracker.Sync(new List<LineStroke>());
            Assert.That(tracker.Coverage, Is.EqualTo(0f));
        }

        private static void AssertSame(LineCoverageTracker tracker, List<LineStroke> strokes, IdealLine[] ideal, in LineScoreParams p)
        {
            var covered = new List<Vector2>();
            LineScoreReport scorer = LineSmoothnessScorer.Score(strokes, ideal, p, covered);
            Assert.That(tracker.Coverage, Is.EqualTo(scorer.OverallCoverage));
            Assert.That(tracker.AvgDeviationCm, Is.EqualTo(scorer.OverallAvgDeviationCm));
            Assert.That(tracker.CoveredSamples, Is.EquivalentTo(covered));
        }

        private static List<LineStroke> Strokes(IdealLine[] ideal, int seed)
        {
            var random = new System.Random(seed);
            var strokes = new List<LineStroke>();
            foreach (IdealLine line in ideal)
            {
                if (random.NextDouble() < 0.4)
                {
                    continue;
                }
                var stroke = new LineStroke();
                foreach (Vector2 v in line.Polyline)
                {
                    stroke.Points.Add(v + new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 0.4f);
                }
                strokes.Add(stroke);
            }
            return strokes;
        }

        [Test]
        public void Texts_NameValueTargetStateAndShare()
        {
            var hose = new ToolReadout
            {
                Tool = HeldTool.Hose, Aim = AimState.Low, AimValue = 22, TargetMin = 30, TargetMax = 85,
                CardScore = 80, CardGrade = InspectionGrade.B, FlowLPerSec = 5f,
            };
            Assert.That(ToolReadoutText.Aim(hose), Is.EqualTo("NEM 22"));
            Assert.That(ToolReadoutText.State(hose), Is.EqualTo("KURU"));
            Assert.That(ToolReadoutText.Target(hose), Is.EqualTo("HEDEF 30–85"));
            Assert.That(ToolReadoutText.Note(hose), Is.EqualTo("NEM NOTU 80 · B"));
            Assert.That(ToolReadoutText.Flow(hose), Is.EqualTo("5 L/SN"));
            hose.Aim = AimState.High;
            Assert.That(ToolReadoutText.State(hose), Is.EqualTo("FAZLA"));

            var mower = new ToolReadout { Tool = HeldTool.Mower, Aim = AimState.High, AimValue = 48, TargetMin = 25, TargetMax = 35 };
            Assert.That(ToolReadoutText.Aim(mower), Is.EqualTo("BOY 48 MM"));
            Assert.That(ToolReadoutText.State(mower), Is.EqualTo("UZUN"));
            mower.Aim = AimState.None;
            Assert.That(ToolReadoutText.State(mower), Is.Empty);
            Assert.That(ToolReadoutText.Hint(HeldTool.Mower, true, "E", "TEKER"), Does.StartWith("E · SEPETİ BOŞALT"));

            var liner = new ToolReadout { Tool = HeldTool.Liner, CardScore = 100, CardGrade = InspectionGrade.APlus };
            Assert.That(ToolReadoutText.Note(liner), Is.EqualTo("ÇİZGİ NOTU 100 · A+"));
            Assert.That(ToolReadoutText.Target(liner), Is.Empty);
        }

        [Test]
        public void SafeCutAndFuelTexts()
        {
            var mower = new ToolReadout { Tool = HeldTool.Mower, SafeCutMm = 45, TargetMin = 25, TargetMax = 40 };
            Assert.That(ToolReadoutText.CutAdvice(mower), Is.EqualTo("ÖNCE 45 MM, SONRA TEKRAR BİÇ"));
            ToolReadout before = mower;
            mower.CutTooDeep = true;
            Assert.That(ToolReadoutText.CutAdvice(mower), Is.EqualTo("ÇOK DERİN · EN AZ 45 MM"));
            Assert.That(mower.Equals(before), Is.False, "the HUD hears about it");
            mower.SafeCutMm = 30;
            Assert.That(ToolReadoutText.CutAdvice(mower), Is.EqualTo("ÇOK DERİN · EN AZ 30 MM"));
            mower.CutTooDeep = false;
            mower.TargetMin = 20;
            mower.TargetMax = 30;
            mower.AdvisedCutMm = 30;
            mower.CutMm = 45;
            Assert.That(ToolReadoutText.CutAdvice(mower), Is.EqualTo("KESİMİ 30 MM'YE İNDİR"));
            before = mower;
            mower.CutMm = 30;
            Assert.That(ToolReadoutText.CutAdvice(mower), Is.EqualTo("BU KESİM UYGUN"));
            Assert.That(mower.Equals(before), Is.False, "turning the wheel changes the line");
            mower.SafeCutMm = 10;
            mower.CutMm = 15;
            mower.AdvisedCutMm = 25;
            Assert.That(ToolReadoutText.CutAdvice(mower), Is.EqualTo("KESİMİ 25 MM'YE ÇIKAR"), "safe for the turf, but below the target");
            mower.SafeCutMm = 0;
            Assert.That(ToolReadoutText.CutAdvice(mower), Is.Empty, "no grass ahead");
            mower = new ToolReadout { Tool = HeldTool.Hose, SafeCutMm = 45 };
            Assert.That(ToolReadoutText.CutAdvice(mower), Is.Empty);

            var cut = new MowerCutInfo { HasFuel = true, FuelSeconds = 48.2f };
            Assert.That(ToolReadoutText.Fuel(cut), Is.EqualTo("49 SN"));
            Assert.That(ToolReadoutText.FuelNote(cut), Is.Empty);
            cut.FuelLow = true;
            Assert.That(ToolReadoutText.FuelNote(cut), Is.EqualTo("YAKIT AZ · KULÜBEDE DOLDUR"));
            cut.FuelEmpty = true;
            Assert.That(ToolReadoutText.FuelNote(cut), Is.EqualTo("YAKIT BİTTİ · KULÜBEDE DOLDUR"));
            Assert.That(ToolReadoutText.Hint(HeldTool.Mower, true, "E", "TEKER", true), Is.EqualTo("E · DEPOYU DOLDUR (BASILI TUT)"));

            MowerCutInfo next = cut;
            next.FuelSeconds -= 0.1f;
            Assert.That(next.SameOnHud(cut), Is.True, "no event per frame");
            next.FuelSeconds -= 1f;
            Assert.That(next.SameOnHud(cut), Is.False);
        }

        /// <summary>
        /// Enough time to run from the farthest corner to the fuel point when
        /// the warning comes.
        /// </summary>
        [Test]
        public void FuelWarning_LeavesTimeToReachTheShed()
        {
            var fuel = AssetDatabase.LoadAssetAtPath<FuelTanksSO>(ProgressionAssetsBuilder.FuelPath);
            var stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumSceneBuilder.StadiumDefinitionPath);
            var half = new Vector2(stadium.pitchLengthM, stadium.pitchWidthM) * 0.5f;
            Vector3 point = StadiumLayout.FuelPoint(half, stadium.boundaryMarginM);
            Assert.That(point.z, Is.GreaterThan(half.y + stadium.boundaryMarginM), "outside the walkable area");
            Assert.That(point.z - half.y - stadium.boundaryMarginM, Is.LessThan(fuel.reachM - 1f), "but in reach");
            float far = Vector2.Distance(new Vector2(-half.x, -half.y), new Vector2(point.x, point.z));
            const float runMps = 6f; // FirstPersonController sprint; pushing without cutting burns nothing
            Assert.That(far / runMps, Is.LessThan(fuel.warningSeconds), $"{far:0} m");
        }

        [Test]
        public void PitchView_UsesTheLeagueLimits_InTextureUnits()
        {
            InspectionStandard s = League(StadiumSceneBuilder.LeagueTier1Path).ToStandard();
            Vector4 mower = PitchViewController.Limits(HeldTool.Mower, s, 50);
            Assert.That(mower.x, Is.EqualTo(0f));
            Assert.That(mower.z, Is.EqualTo(s.IdealHeightMinMm / 60f).Within(1e-5f));
            Assert.That(mower.w, Is.EqualTo(s.IdealHeightMaxMm / 60f).Within(1e-5f));
            Vector4 hose = PitchViewController.Limits(HeldTool.Hose, s, 50);
            Assert.That((hose.x, hose.z, hose.w), Is.EqualTo((2f, s.MoistureMin / 100f, s.MoistureMax / 100f)));
            Vector4 fork = PitchViewController.Limits(HeldTool.Fork, s, 50);
            Assert.That((fork.x, fork.z, fork.w), Is.EqualTo((3f, s.DamageCellThreshold / 100f, 0.5f)));
            Assert.That(PitchViewController.Limits(HeldTool.Liner, s, 50).x, Is.EqualTo(1f));
        }

        [Test]
        public void Legend_NamesBothSides_AndOnlyMissingForTheLiner()
        {
            Assert.That(ToolReadoutText.LegendLow(HeldTool.Hose), Is.EqualTo("KURU"));
            Assert.That(ToolReadoutText.LegendHigh(HeldTool.Hose), Is.EqualTo("FAZLA"));
            Assert.That(ToolReadoutText.LegendHigh(HeldTool.Fork), Is.EqualTo("KEL"));
            Assert.That(ToolReadoutText.LegendLow(HeldTool.Liner), Is.EqualTo("EKSİK ÇİZGİ"));
            Assert.That(ToolReadoutText.LegendHigh(HeldTool.Liner), Is.Empty);
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<BoolEventChannelSO>(StadiumSceneBuilder.PitchViewChannelPath));
        }

        [Test]
        public void ReadoutChannel_Exists()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<ToolReadoutEventChannelSO>(StadiumSceneBuilder.ToolReadoutChannelPath),
                "OnToolReadout channel missing — run the scene builder.");
        }
    }
}
