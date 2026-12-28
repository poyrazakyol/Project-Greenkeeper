using System.Collections.Generic;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// One-third rule on the shipped mowers, stadium and growth (M.10d): a
    /// player who mows at the height the HUD calls safe never stresses a
    /// blade, day 1's default cut is safe everywhere, and a cut that is too
    /// deep yellows the turf, costs damage points and heals in 1–2 nights.
    /// </summary>
    public class CutStressTests
    {
        private static StadiumDefinitionSO _stadium;
        private static GrassGrowthProfileSO _growth;
        private static ToolDefinitionSO _mower;
        private PitchGrid _grid;
        private readonly List<Vector2Int> _buffer = new List<Vector2Int>();

        [SetUp]
        public void SetUp()
        {
            _stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>(StadiumSceneBuilder.StadiumDefinitionPath);
            _growth = AssetDatabase.LoadAssetAtPath<GrassGrowthProfileSO>(StadiumSceneBuilder.GrowthProfileAssetPath);
            _mower = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(StadiumSceneBuilder.MowerDefinitionPath);
            _grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent);
            PitchGridInitializer.Initialize(_grid, _stadium.ToInitParams());
        }

        [TearDown]
        public void TearDown() => _grid.Dispose();

        [TestCase(58f, 40f)] // Poyraz's case: 35 would take 40 % off
        [TestCase(45f, 30f)]
        [TestCase(45.2f, 35f)]
        [TestCase(30f, 20f)]
        [TestCase(12f, 10f)]
        [TestCase(80f, 45f)] // no step is high enough: the highest one
        public void SafeStep_IsATwoThirdsHeight_RoundedUp(float tallest, float expected)
        {
            Assert.That(CutStress.SafeStepMm(tallest, _mower.cutHeightStepsMm, _mower.ToCutStress()), Is.EqualTo(expected));
        }

        [TestCase(StadiumSceneBuilder.MowerDefinitionPath)]
        [TestCase(StadiumSceneBuilder.MowerProDefinitionPath)]
        public void DefaultCut_OnDayOne_StressesNoCell(string mowerPath)
        {
            var mower = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(mowerPath);
            var p = new MowCutParams { CutHeightMm = mower.cutHeightStepsMm[mower.defaultStepIndex], Stress = mower.ToCutStress() };
            foreach (CellState c in _grid.Cells)
            {
                if (MowSweep.ApplyCut(c, p).Stressed)
                {
                    Assert.Fail($"{(float)c.GrassHeightMm} mm");
                }
            }
        }

        /// <summary>
        /// Several days of mowing criss-cross at whatever the HUD says, read
        /// from the disc around the deck like the HUD does (10 times a second,
        /// the deck moves up to 0.7 m in between).
        /// </summary>
        [Test]
        public void FollowingTheHud_NeverStressesTheTurf()
        {
            CutStressParams stress = _mower.ToCutStress();
            var random = new Unity.Mathematics.Random(7u);
            var swath = new List<Vector2Int>();
            var cells = _grid.Cells;
            int cut = 0;
            for (int day = 1; day <= 8; day++)
            {
                for (int pass = 0; pass < 40; pass++)
                {
                    var a = new Vector3(random.NextFloat(-52f, 52f), 0f, random.NextFloat(-34f, 34f));
                    var b = new Vector3(random.NextFloat(-52f, 52f), 0f, random.NextFloat(-34f, 34f));
                    int steps = Mathf.CeilToInt(Vector3.Distance(a, b) / 0.7f);
                    for (int s = 0; s < steps; s++)
                    {
                        Vector3 from = Vector3.Lerp(a, b, s / (float)steps);
                        Vector3 to = Vector3.Lerp(a, b, (s + 1) / (float)steps);
                        float safe = CutStress.SafeStepMm(
                            CutStress.TallestMm(_grid, from, _mower.safeCutScanRadiusM, _buffer), _mower.cutHeightStepsMm, stress);
                        CapsuleCells.Collect(_grid, from, to, 0.6f, swath);
                        foreach (Vector2Int c in swath)
                        {
                            int i = _grid.IndexOf(c.x, c.y);
                            MowCutResult r = MowSweep.ApplyCut(cells[i], new MowCutParams { CutHeightMm = safe, Stress = stress });
                            if (r.Stressed)
                            {
                                Assert.Fail($"day {day}: {(float)cells[i].GrassHeightMm} mm cut to {safe}");
                            }
                            cut += r.CutMm > 0f ? 1 : 0;
                            cells[i] = r.Cell;
                        }
                    }
                }
                NightPipeline.Run(cells, _grid.Width, _grid.Height, _growth.ToErosionParams(), _growth.ToParams(), 1337u, day);
            }
            Assert.That(cut, Is.GreaterThan(20000), "the test really mowed");
        }

        [Test]
        public void DeepCut_HealsInOneOrTwoNights_ButNotUnderHeavyDamage()
        {
            CutStressParams stress = _mower.ToCutStress();
            DayEndParams night = _growth.ToParams();
            using var cells = new NativeArray<CellState>(3, Allocator.Temp);
            var a = cells;
            a[0] = MowSweep.ApplyCut(new CellState { GrassHeightMm = (half)50f, Health = 70, Moisture = 50 },
                new MowCutParams { CutHeightMm = 30f, Stress = stress }).Cell;
            a[1] = MowSweep.ApplyCut(new CellState { GrassHeightMm = (half)58f, Health = 70, Moisture = 50 },
                new MowCutParams { CutHeightMm = 10f, Stress = stress }).Cell;
            a[2] = new CellState { GrassHeightMm = (half)30f, Health = 40, Moisture = 50, Damage = 60 };
            Assert.That(a[0].Health, Is.LessThan(60), "a cut over the limit shows");
            PitchDayEndSimulation.Run(a, night, 1u);
            Assert.That(a[0].Health, Is.EqualTo(70), "mild: one night");
            Assert.That(a[1].Health, Is.LessThan(60), "worst: still visible after one night");
            PitchDayEndSimulation.Run(a, night, 2u);
            Assert.That(a[1].Health, Is.EqualTo(70), "worst: two nights");
            Assert.That(a[2].Health, Is.EqualTo(40), "torn turf waits for the fork");
        }

        [Test]
        public void StressedTurf_CountsAsHalfDamaged_OnTheCardAndTheHud()
        {
            var league = AssetDatabase.LoadAssetAtPath<LeagueStandardSO>(StadiumSceneBuilder.LeagueTier1Path);
            InspectionStandard s = league.ToStandard();
            bool[] mask = PitchInspection.BuildPitchMask(_grid, _stadium.pitchLengthM, _stadium.pitchWidthM);
            var cells = _grid.Cells;
            int n = 0;
            int stressed = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                if (!mask[i]) continue;
                if (n++ % 10 == 0)
                {
                    CellState c = cells[i];
                    c.Health = 50;
                    cells[i] = c;
                    stressed++;
                }
            }
            float ratio = PitchInspection.MeasureDamagedRatio(cells, mask, s);
            Assert.That(ratio, Is.EqualTo(0.5f * stressed / n).Within(1e-5f));
            Assert.That(ToolReadoutRules.Damage(cells, mask, s).CardScore, Is.EqualTo(PitchInspection.DamageScore(ratio, s)));
            Assert.That(PitchInspection.DamageScore(ratio, s), Is.LessThan(100f));
        }
    }
}
