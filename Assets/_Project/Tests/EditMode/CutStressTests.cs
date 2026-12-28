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

        /// <summary>
        /// The number of the HUD's advice, for every grass height and both
        /// leagues: always safe, inside the target as soon as one pass can
        /// reach it, and whoever keeps following it ends inside the target.
        /// </summary>
        [TestCase(25f, 40f)]
        [TestCase(20f, 30f)]
        public void AdvisedCut_IsSafe_AndEndsInTheTarget(float min, float max)
        {
            CutStressParams stress = _mower.ToCutStress();
            for (float tall = 15f; tall <= 60f; tall += 0.5f)
            {
                float grass = tall;
                for (int pass = 0; pass < 4 && (pass == 0 || grass > max); pass++)
                {
                    float safe = CutStress.SafeStepMm(grass, _mower.cutHeightStepsMm, stress);
                    float cut = CutStress.AdvisedStepMm(safe, min, max, _mower.cutHeightStepsMm);
                    Assert.That(System.Array.IndexOf(_mower.cutHeightStepsMm, cut), Is.GreaterThanOrEqualTo(0), $"{cut} is a step");
                    Assert.That(cut, Is.GreaterThanOrEqualTo(safe), $"{grass} mm");
                    if (safe <= max)
                    {
                        Assert.That(cut, Is.InRange(min, max), $"{grass} mm");
                    }
                    grass = Mathf.Min(grass, cut);
                }
                Assert.That(grass, Is.LessThanOrEqualTo(max), $"from {tall} mm");
            }
            Assert.That(CutStress.AdvisedStepMm(30f, 20f, 30f, _mower.cutHeightStepsMm), Is.EqualTo(30f));
            Assert.That(CutStress.AdvisedStepMm(20f, 20f, 30f, _mower.cutHeightStepsMm), Is.EqualTo(25f));
            Assert.That(CutStress.AdvisedStepMm(45f, 25f, 40f, _mower.cutHeightStepsMm), Is.EqualTo(45f), "out of reach");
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
        /// from the strip ahead like the HUD does (10 times a second, the deck
        /// moves up to 0.7 m in between). The grace time plays no part here.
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
                            CutStress.TallestAheadMm(_grid, from, (b - a).normalized, Vector3.zero, _mower.safeCutLookAheadM, 0.6f, _buffer),
                            _mower.cutHeightStepsMm, stress);
                        CapsuleCells.Collect(_grid, from, to, 0.6f, swath);
                        var lane = new Vector2(b.x - a.x, b.z - a.z).normalized;
                        foreach (Vector2Int c in swath)
                        {
                            int i = _grid.IndexOf(c.x, c.y);
                            MowCutResult r = MowSweep.ApplyCut(cells[i], new MowCutParams
                            {
                                CutHeightMm = safe,
                                Stress = CapsuleCells.InLane(_grid, c, to, lane, 0.6f) ? stress : default
                            });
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

        private ToolContext At(Vector3 position, Vector3 forward) =>
            new ToolContext(position, forward, new Ray(position + Vector3.up * 1.6f, Vector3.down), _grid, _ => { });

        private static void SetCut(MowerTool mower, float mm)
        {
            while (mower.CurrentCutHeightMm < mm) mower.CycleHeightStep(1);
            while (mower.CurrentCutHeightMm > mm) mower.CycleHeightStep(-1);
        }

        private float Safe(ToolDefinitionSO d, Vector3 player, Vector3 forward, Vector3 moved = default) => CutStress.SafeStepMm(
            CutStress.TallestAheadMm(_grid, player + forward * d.mowForwardOffsetM, forward, moved, d.safeCutLookAheadM, d.mowWidthM * 0.5f, _buffer),
            d.cutHeightStepsMm, d.ToCutStress());

        /// <summary>
        /// The real tool on winding paths: the player wants 25 mm, reads the
        /// HUD 10 times a second and turns the wheel 0.3 s later. The same
        /// player ignoring the HUD wears the turf, so the test can fail.
        /// </summary>
        [TestCase(StadiumSceneBuilder.MowerDefinitionPath)]
        [TestCase(StadiumSceneBuilder.MowerProDefinitionPath)]
        [TestCase("Assets/_Project/Data/Tool_StadiumMower.asset")]
        public void FollowingTheHud_OnWindingPaths_NeverStressesTheTurf(string path)
        {
            var d = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(path);
            var random = new Unity.Mathematics.Random(11u);
            const float dt = 1f / 60f;
            for (int day = 1; day <= 4; day++)
            {
                var mower = new MowerTool(d);
                Vector3 at = Vector3.zero, last = at;
                float side = 0f;
                float heading = 0f, turn = 0f;
                var seen = new Queue<float>();
                SetCut(mower, Mathf.Max(25f, Safe(d, at, Vector3.forward)));
                for (int frame = 0; frame < 60 * 240; frame++)
                {
                    if (frame % 45 == 0) turn = random.NextFloat(-90f, 90f);
                    if (frame % 90 == 0) side = random.NextInt(4) == 0 ? random.NextFloat(-1f, 1f) : 0f; // also sideways
                    heading += turn * dt;
                    Vector3 forward = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
                    at += (forward + Vector3.Cross(Vector3.up, forward) * (side * 2f)).normalized * (5.5f * dt);
                    if (Mathf.Abs(at.x) > 48f || Mathf.Abs(at.z) > 30f) heading += 180f * dt; // back inside
                    at = new Vector3(Mathf.Clamp(at.x, -52f, 52f), 0f, Mathf.Clamp(at.z, -34f, 34f));
                    if (frame % 6 == 0)
                    {
                        seen.Enqueue(Safe(d, at, forward, at - last));
                        last = at;
                        if (seen.Count > 3) SetCut(mower, Mathf.Max(25f, seen.Dequeue()));
                    }
                    if (mower.BasketFull) mower.RestoreRuntime(mower.HeightStepIndex, 0f);
                    mower.OnUseHeld(At(at, forward), dt);
                    if (mower.StressedTurf) Assert.Fail($"day {day}, {frame * dt:0.0} s, {at}");
                }
                NightPipeline.Run(_grid.Cells, _grid.Width, _grid.Height, _growth.ToErosionParams(), _growth.ToParams(), 1337u, day);
            }
            PitchGridInitializer.Initialize(_grid, _stadium.ToInitParams());
            var deaf = new MowerTool(d);
            SetCut(deaf, 25f);
            for (int k = 0; k < 120; k++) deaf.OnUseHeld(At(new Vector3(0f, 0f, k * 0.09f), Vector3.forward), dt);
            Assert.That(deaf.StressedTurf, Is.True, "25 mm on the first day is too deep");
        }

        /// <summary>Poyraz, midway stop: in a mown strip the tall grass beside it kept the limit at 40.</summary>
        [Test]
        public void InAMownStrip_TheTallGrassBesideItDoesNotCount()
        {
            var cells = _grid.Cells;
            for (int i = 0; i < cells.Length; i++)
            {
                CellState c = cells[i];
                c.GrassHeightMm = (half)55f;
                cells[i] = c;
            }
            var mower = new MowerTool(_mower);
            SetCut(mower, 40f);
            for (float z = 0f; z < 20f; z += 0.1f) mower.OnUseHeld(At(new Vector3(3.25f, 0f, z), Vector3.forward), 0.02f);
            foreach (float drift in new[] { -0.24f, -0.1f, 0f, 0.15f, 0.24f })
            {
                Assert.That(Safe(_mower, new Vector3(3.25f + drift, 0f, 4f), Vector3.forward), Is.LessThanOrEqualTo(30f), $"drift {drift}");
            }
            Assert.That(Safe(_mower, new Vector3(5.25f, 0f, 4f), Vector3.forward), Is.EqualTo(40f), "the strip that was not mown");
        }

        [Test]
        public void DeepCut_IsForgivenForAMoment_ThenStresses_AndTheHighestStepNeverDoes()
        {
            var cells = _grid.Cells;
            for (int i = 0; i < cells.Length; i++)
            {
                CellState c = cells[i];
                c.GrassHeightMm = (half)80f;
                cells[i] = c;
            }
            var mower = new MowerTool(_mower);
            SetCut(mower, 25f);
            float stressedAt = -1f;
            for (int k = 0; k < 120 && stressedAt < 0f; k++)
            {
                mower.OnUseHeld(At(new Vector3(0f, 0f, k * 0.07f), Vector3.forward), 1f / 60f);
                stressedAt = mower.StressedTurf ? k / 60f : -1f;
            }
            Assert.That(stressedAt, Is.InRange(_mower.stressGraceSeconds, _mower.stressGraceSeconds + 0.3f));

            var highest = new MowerTool(_mower);
            SetCut(highest, 45f);
            for (int k = 0; k < 240; k++) highest.OnUseHeld(At(new Vector3(10f, 0f, k * 0.07f), Vector3.forward), 1f / 60f);
            Assert.That(highest.StressedTurf, Is.False, "no higher setting exists");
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
