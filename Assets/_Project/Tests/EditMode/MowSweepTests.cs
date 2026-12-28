using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Pure mowing core (TDD §4.2): the per-cell cut rule including the
    /// one-third rule (GDD §3.1.1, M.10d). Capsule cell selection moved to
    /// CapsuleCellsTests at M.2.
    /// </summary>
    public class MowSweepTests
    {
        private static CutStressParams Stress() => new CutStressParams
        {
            SafeFraction = 1f / 3f,
            StressFraction = 0.38f,
            FullFraction = 0.6f,
            MinHealthLoss = 12,
            MaxHealthLoss = 35,
            HealthFloor = 35
        };

        private static MowCutParams DefaultParams(float cutHeightMm)
        {
            return new MowCutParams
            {
                CutHeightMm = cutHeightMm,
                MoveDir = new Vector2(0f, 1f),
                Stress = Stress()
            };
        }

        [Test]
        public void ApplyCut_TallerGrass_CutsToSettingAndWritesPattern()
        {
            var cell = new CellState { GrassHeightMm = (half)36f, Health = 70 };
            var p = DefaultParams(25f);
            p.MoveDir = new Vector2(0.6f, 0.8f);

            MowCutResult result = MowSweep.ApplyCut(cell, p);

            Assert.That((float)result.Cell.GrassHeightMm, Is.EqualTo(25f).Within(0.05f));
            Assert.That(result.CutMm, Is.EqualTo(11f).Within(0.05f));
            Assert.That((float)result.Cell.PatternDirX, Is.EqualTo(0.6f).Within(0.001f));
            Assert.That((float)result.Cell.PatternDirY, Is.EqualTo(0.8f).Within(0.001f));
            Assert.That(result.Cell.Health, Is.EqualTo(70), "less than a third is off: no stress");
        }

        [Test]
        public void ApplyCut_ShorterGrass_IsUntouched()
        {
            var cell = new CellState { GrassHeightMm = (half)20f, Health = 70 };

            MowCutResult result = MowSweep.ApplyCut(cell, DefaultParams(25f));

            Assert.That(result.CutMm, Is.EqualTo(0f));
            Assert.That((float)result.Cell.GrassHeightMm, Is.EqualTo(20f).Within(0.05f));
            Assert.That((float)result.Cell.PatternDirX, Is.EqualTo(0f),
                "Pattern is laid only where blades are cut.");
        }

        // One pass may take a third; the turf suffers above 38 %.
        [TestCase(45f, 30f, 70)]   // exactly a third
        [TestCase(50f, 31.5f, 70)] // 37 %: over the HUD's limit, still covered
        [TestCase(50f, 30.5f, 57)] // 39 %: just over
        [TestCase(50f, 20f, 35)]   // 60 %: full loss
        [TestCase(50f, 10f, 35)]   // 80 %: no worse than full
        [TestCase(20f, 25f, 70)]   // nothing cut
        public void ApplyCut_OneThirdRule_CostsHealthByExcess(float grassMm, float settingMm, int expectedHealth)
        {
            var cell = new CellState { GrassHeightMm = (half)grassMm, Health = 70 };

            MowCutResult result = MowSweep.ApplyCut(cell, DefaultParams(settingMm));

            Assert.That(result.Cell.Health, Is.EqualTo(expectedHealth).Within(1));
            Assert.That(result.Stressed, Is.EqualTo(expectedHealth < 70));
        }

        [Test]
        public void ApplyCut_StressStopsAtTheFloor_AndNeverHeals()
        {
            MowCutResult low = MowSweep.ApplyCut(new CellState { GrassHeightMm = (half)50f, Health = 40 }, DefaultParams(10f));
            Assert.That(low.Cell.Health, Is.EqualTo(35), "floor");
            MowCutResult below = MowSweep.ApplyCut(new CellState { GrassHeightMm = (half)50f, Health = 10 }, DefaultParams(10f));
            Assert.That(below.Cell.Health, Is.EqualTo(10), "already below the floor (neglect): unchanged");
        }

        [Test]
        public void ApplyCut_HighThenLow_OnTheSameDay_IsFree()
        {
            MowCutResult first = MowSweep.ApplyCut(new CellState { GrassHeightMm = (half)58f, Health = 70 }, DefaultParams(40f));
            MowCutResult second = MowSweep.ApplyCut(first.Cell, DefaultParams(30f));
            Assert.That(second.Cell.Health, Is.EqualTo(70));
            Assert.That((float)second.Cell.GrassHeightMm, Is.EqualTo(30f).Within(0.05f));
        }
    }
}
