using Greenkeeper.Core;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.5a match damage generator: determinism, zone concentration, kick-off
    /// conditions (wet ground, long grass) and write invariants. Synthetic
    /// grids with the stadium's real size (212×140 @ 0.5 m, 105×68 m pitch)
    /// and the profile's default values.
    /// </summary>
    public class MatchDamageTests
    {
        private PitchGrid _grid;
        private bool[] _mask;
        private MatchDamageParams _p;

        [SetUp]
        public void SetUp()
        {
            _grid = new PitchGrid(212, 140, 0.5f, new Vector2(-53f, -35f), Allocator.Persistent);
            _mask = PitchInspection.BuildPitchMask(_grid, 105f, 68f);
            var stadium = ScriptableObject.CreateInstance<StadiumDefinitionSO>();
            var profile = ScriptableObject.CreateInstance<MatchDamageProfileSO>();
            _p = profile.ToParams(stadium);
            Object.DestroyImmediate(stadium);
            Object.DestroyImmediate(profile);
            Fill(30f, 50);
        }

        [TearDown]
        public void TearDown()
        {
            _grid.Dispose();
        }

        private void Fill(float heightMm, byte moisture, byte damage = 0)
        {
            InspectionTestUtil.FillAll(_grid, heightMm, moisture, damage, 37);
        }

        private byte[] Damage()
        {
            var d = new byte[_grid.CellCount];
            for (int i = 0; i < d.Length; i++)
            {
                d[i] = _grid.Cells[i].Damage;
            }
            return d;
        }

        private float MeanDamageIn(System.Func<float, float, bool> region)
        {
            double sum = 0;
            int n = 0;
            for (int y = 0; y < _grid.Height; y++)
            {
                for (int x = 0; x < _grid.Width; x++)
                {
                    Vector3 c = _grid.CellToWorldCenter(x, y);
                    if (_mask[_grid.IndexOf(x, y)] && region(Mathf.Abs(c.x), Mathf.Abs(c.z)))
                    {
                        sum += _grid.Cells[_grid.IndexOf(x, y)].Damage;
                        n++;
                    }
                }
            }
            Assert.That(n, Is.GreaterThan(0));
            return (float)(sum / n);
        }

        // --- Determinism ---

        [Test]
        public void SameGridAndSeed_IdenticalDamageAndReport()
        {
            uint seed = MatchDamageGenerator.MatchSeed(1337, 3);
            MatchDamageReport a = MatchDamageGenerator.Apply(_grid, _mask, _p, seed);
            byte[] first = Damage();

            Fill(30f, 50);
            MatchDamageReport b = MatchDamageGenerator.Apply(_grid, _mask, _p, seed);

            CollectionAssert.AreEqual(first, Damage());
            Assert.AreEqual(a.DivotCount, b.DivotCount);
            Assert.AreEqual(a.DamagedCellCount, b.DamagedCellCount);
            Assert.AreEqual(a.BaldCellCount, b.BaldCellCount);
            Assert.AreEqual(a.AddedDamageAvg, b.AddedDamageAvg);
        }

        [Test]
        public void DifferentMatchDay_DifferentPattern()
        {
            MatchDamageGenerator.Apply(_grid, _mask, _p, MatchDamageGenerator.MatchSeed(1337, 3));
            byte[] day3 = Damage();
            Fill(30f, 50);
            MatchDamageGenerator.Apply(_grid, _mask, _p, MatchDamageGenerator.MatchSeed(1337, 6));
            CollectionAssert.AreNotEqual(day3, Damage());
        }

        [Test]
        public void MatchSeed_DependsOnDayAndStadium()
        {
            Assert.AreNotEqual(MatchDamageGenerator.MatchSeed(1337, 3), MatchDamageGenerator.MatchSeed(1337, 6));
            Assert.AreNotEqual(MatchDamageGenerator.MatchSeed(1337, 3), MatchDamageGenerator.MatchSeed(42, 3));
            Assert.AreNotEqual(0u, MatchDamageGenerator.MatchSeed(0, 0));
        }

        // --- Zones (TDD §7) ---

        [Test]
        public void ZoneDensity_GoalMouth_GT_Corridor_GT_Wing_GT_Corner()
        {
            float goal = MatchDamageZones.Density(52.5f - 6f, 0f, _p);
            float corridor = MatchDamageZones.Density(0f, 0f, _p);
            float wing = MatchDamageZones.Density(20f, 34f - 5f, _p);
            float corner = MatchDamageZones.Density(52.5f - 1.5f, 34f - 1.5f, _p);
            Assert.That(goal, Is.GreaterThan(corridor));
            Assert.That(corridor, Is.GreaterThan(wing));
            Assert.That(wing, Is.GreaterThan(corner));
        }

        [Test]
        public void ZoneDensity_IsSymmetricAndInUnitRange()
        {
            for (float x = -52.5f; x <= 52.5f; x += 3.5f)
            {
                for (float z = -34f; z <= 34f; z += 3.4f)
                {
                    float d = MatchDamageZones.Density(x, z, _p);
                    Assert.That(d, Is.InRange(0f, 1f));
                    Assert.AreEqual(d, MatchDamageZones.Density(-x, z, _p), 1e-5f);
                    Assert.AreEqual(d, MatchDamageZones.Density(x, -z, _p), 1e-5f);
                }
            }
        }

        [Test]
        public void AppliedDamage_ConcentratesInGoalMouths_ThenCorridor_ThenWings_ThenCorners()
        {
            // Averaged over four matches on fresh grids: divots are random.
            float goal = 0f, corridor = 0f, wing = 0f, corner = 0f;
            for (int day = 3; day <= 12; day += 3)
            {
                Fill(30f, 50);
                MatchDamageGenerator.Apply(_grid, _mask, _p, MatchDamageGenerator.MatchSeed(1337, day));
                goal += MeanDamageIn((ax, az) => ax >= 44f && ax <= 50f && az <= 4f);
                corridor += MeanDamageIn((ax, az) => ax <= 10f && az <= 3f);
                wing += MeanDamageIn((ax, az) => ax <= 20f && az >= 27f && az <= 31f);
                corner += MeanDamageIn((ax, az) => ax >= 49f && az >= 30.5f);
            }
            TestContext.WriteLine($"goal {goal / 4:0.0} corridor {corridor / 4:0.0} wing {wing / 4:0.0} corner {corner / 4:0.0}");
            Assert.That(goal, Is.GreaterThan(corridor));
            Assert.That(corridor, Is.GreaterThan(wing));
            Assert.That(wing, Is.GreaterThan(corner));
        }

        // --- Write invariants ---

        [Test]
        public void OutsidePitchMask_StaysUndamaged()
        {
            MatchDamageGenerator.Apply(_grid, _mask, _p, 99u);
            for (int i = 0; i < _mask.Length; i++)
            {
                if (!_mask[i])
                {
                    Assert.AreEqual(0, _grid.Cells[i].Damage, $"cell {i}");
                }
            }
        }

        [Test]
        public void ExistingDamage_NeverDecreases_AndClampsAt100()
        {
            Fill(30f, 50, 95);
            MatchDamageGenerator.Apply(_grid, _mask, _p, 7u);
            for (int i = 0; i < _grid.CellCount; i++)
            {
                Assert.That(_grid.Cells[i].Damage, Is.InRange(95, 100));
            }
        }

        [Test]
        public void OnlyDamageChanges()
        {
            var before = new CellState[_grid.CellCount];
            _grid.Cells.CopyTo(before);
            MatchDamageGenerator.Apply(_grid, _mask, _p, 11u);
            for (int i = 0; i < before.Length; i++)
            {
                CellState after = _grid.Cells[i];
                Assert.AreEqual((float)before[i].GrassHeightMm, (float)after.GrassHeightMm);
                Assert.AreEqual(before[i].Moisture, after.Moisture);
                Assert.AreEqual(before[i].Health, after.Health);
                Assert.AreEqual(before[i].PaintCoverage, after.PaintCoverage);
                Assert.AreEqual(before[i].ZoneId, after.ZoneId);
            }
        }

        [Test]
        public void Divots_AreBald_AndRespectMinimumSpacing()
        {
            MatchDamageReport r = MatchDamageGenerator.Apply(_grid, _mask, _p, MatchDamageGenerator.MatchSeed(1337, 3));
            Assert.That(r.DivotCount, Is.GreaterThan(50));
            Assert.That(r.BaldCellCount, Is.GreaterThan(r.DivotCount), "each divot leaves bald cells");
            // Disc area ≥ π r² / cell² ≈ 4.5 cells: spacing keeps them from merging into fewer.
            float pitchArea = 105f * 68f;
            float maxPacked = pitchArea / (Mathf.PI * Mathf.Pow(_p.DivotMinSpacingM * 0.5f, 2f));
            Assert.That(r.DivotCount, Is.LessThan(maxPacked));
        }

        // --- Kick-off conditions (GDD §3.2.1) ---

        [Test]
        public void WetGround_DamagesMore()
        {
            uint seed = MatchDamageGenerator.MatchSeed(1337, 3);
            Fill(30f, 50);
            MatchDamageReport dry = MatchDamageGenerator.Apply(_grid, _mask, _p, seed);
            Fill(30f, 88);
            MatchDamageReport wet = MatchDamageGenerator.Apply(_grid, _mask, _p, seed);
            TestContext.WriteLine($"dry: {dry.DivotCount} divots, +{dry.AddedDamageAvg:0.0} | wet: {wet.DivotCount} divots, +{wet.AddedDamageAvg:0.0}");
            Assert.That(wet.DivotCount, Is.GreaterThan(dry.DivotCount));
            Assert.That(wet.AddedDamageAvg, Is.GreaterThan(dry.AddedDamageAvg * 1.2f));
            Assert.That(wet.WetBoostAvg, Is.GreaterThan(1.4f));
            Assert.AreEqual(1f, dry.WetBoostAvg, 1e-4f);
        }

        [Test]
        public void LongGrass_DamagesMore()
        {
            uint seed = MatchDamageGenerator.MatchSeed(1337, 3);
            Fill(30f, 50);
            MatchDamageReport mowed = MatchDamageGenerator.Apply(_grid, _mask, _p, seed);
            Fill(55f, 50);
            MatchDamageReport longGrass = MatchDamageGenerator.Apply(_grid, _mask, _p, seed);
            Assert.That(longGrass.DivotCount, Is.GreaterThan(mowed.DivotCount));
            Assert.That(longGrass.AddedDamageAvg, Is.GreaterThan(mowed.AddedDamageAvg * 1.15f));
            Assert.That(longGrass.LongGrassBoostAvg, Is.GreaterThan(1.3f));
        }

        [Test]
        public void Wear_IsMonotoneInMoistureAndHeight()
        {
            MatchDamageParams wearOnly = _p;
            wearOnly.DivotAttempts = 0;
            float previous = -1f;
            for (int moisture = 40; moisture <= 100; moisture += 10)
            {
                Fill(30f, (byte)moisture);
                float added = MatchDamageGenerator.Apply(_grid, _mask, wearOnly, 5u).AddedDamageAvg;
                Assert.That(added, Is.GreaterThanOrEqualTo(previous), $"moisture {moisture}");
                previous = added;
            }
            previous = -1f;
            for (int height = 20; height <= 60; height += 5)
            {
                Fill(height, 50);
                float added = MatchDamageGenerator.Apply(_grid, _mask, wearOnly, 5u).AddedDamageAvg;
                Assert.That(added, Is.GreaterThanOrEqualTo(previous), $"height {height}");
                previous = added;
            }
        }
    }
}
