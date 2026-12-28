using System.Collections.Generic;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Divot fork (M.6) against a real PitchGrid and a fake stamp sink: damage
    /// goes down and never below 0, only the aimed disc and only damaged cells
    /// are touched, bald turf is re-laid short with a regrowth counter, a
    /// finished cell gets the health floor, no aim = no write, height stamps
    /// only where the height dropped, and the visual sync flag is raised.
    /// </summary>
    public class RepairToolTests
    {
        private const float Dt = 1f / 60f;

        private StadiumDefinitionSO _stadium;
        private PitchGrid _grid;
        private RepairToolDefinitionSO _definition;
        private RepairTool _fork;
        private readonly List<StampRequest> _stamps = new List<StampRequest>();

        [SetUp]
        public void SetUp()
        {
            _stadium = ScriptableObject.CreateInstance<StadiumDefinitionSO>();
            _grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent);
            for (int i = 0; i < _grid.Cells.Length; i++)
            {
                _grid.Cells[i] = new CellState { GrassHeightMm = (half)30f, Health = 60, Moisture = 50 };
            }

            _definition = ScriptableObject.CreateInstance<RepairToolDefinitionSO>();
            _definition.maxRangeM = 3.5f;
            _definition.repairRadiusM = 0.7f;
            _definition.repairRatePerSec = 90f;
            _definition.reseedAboveDamage = 50;
            _definition.regrowHeightMm = 8f;
            _definition.regrowthNights = 4;
            _definition.healthFloorOnRepair = 70;

            _fork = new RepairTool(_definition);
            _stamps.Clear();
            _fork.OnEquip(ContextAimingAt(0f, 0f));
        }

        [TearDown]
        public void TearDown()
        {
            _grid.Dispose();
            Object.DestroyImmediate(_definition);
            Object.DestroyImmediate(_stadium);
        }

        private ToolContext ContextAimingAt(float x, float z)
        {
            var origin = new Vector3(x, 1.6f, z);
            return new ToolContext(origin, Vector3.forward, new Ray(origin, Vector3.down), _grid, s => _stamps.Add(s));
        }

        private int Index(float x, float z)
        {
            Assert.That(_grid.TryWorldToCell(new Vector3(x, 0f, z), out int cx, out int cy), Is.True);
            return _grid.IndexOf(cx, cy);
        }

        private void SetDamage(float x, float z, byte damage)
        {
            int i = Index(x, z);
            CellState c = _grid.Cells[i];
            c.Damage = damage;
            _grid.Cells[i] = c;
        }

        private CellState At(float x, float z) => _grid.Cells[Index(x, z)];

        private void Hold(ToolContext ctx, float seconds)
        {
            int frames = Mathf.RoundToInt(seconds / Dt);
            for (int f = 0; f < frames; f++)
            {
                _fork.OnUseHeld(ctx, Dt);
            }
        }

        [Test]
        public void Hold_ReducesDamage()
        {
            SetDamage(0.1f, 0.1f, 40);
            Hold(ContextAimingAt(0.1f, 0.1f), 0.2f); // 90/s * 0.2 = 18
            Assert.That((int)At(0.1f, 0.1f).Damage, Is.EqualTo(22).Within(1));
            Assert.That(_fork.RepairedThisFrame, Is.True);
        }

        [Test]
        public void LongHold_StopsAtZero_NoUnderflow()
        {
            SetDamage(0.1f, 0.1f, 5);
            Hold(ContextAimingAt(0.1f, 0.1f), 3f);
            Assert.That(At(0.1f, 0.1f).Damage, Is.EqualTo(0));
            Assert.That(_fork.RepairedThisFrame, Is.False, "Nothing left to repair.");
        }

        [Test]
        public void Repair_TouchesOnlyTheDisc_AndOnlyDamagedCells()
        {
            SetDamage(0.1f, 0.1f, 40);
            SetDamage(3f, 3f, 40);  // outside the 0.7 m disc
            Hold(ContextAimingAt(0.1f, 0.1f), 1f);

            Assert.That(At(3f, 3f).Damage, Is.EqualTo(40), "Outside the disc nothing changes.");
            CellState clean = At(-0.4f, 0.1f); // inside the disc, never damaged
            Assert.That((float)clean.GrassHeightMm, Is.EqualTo(30f), "Repairing good grass does not cut it.");
            Assert.That(clean.Health, Is.EqualTo(60), "A clean cell gets no health floor.");
            Assert.That(clean.RegrowthNights, Is.EqualTo(0));
        }

        [Test]
        public void BaldCell_IsReseededShort_WithRegrowthCounter()
        {
            SetDamage(0.1f, 0.1f, 80); // bald
            SetDamage(0.6f, 0.1f, 30); // worn, not bald
            _fork.OnUseHeld(ContextAimingAt(0.1f, 0.1f), Dt * 2f);

            CellState bald = At(0.1f, 0.1f);
            Assert.That((float)bald.GrassHeightMm, Is.EqualTo(8f).Within(0.01f));
            Assert.That(bald.RegrowthNights, Is.EqualTo(4));
            CellState worn = At(0.6f, 0.1f);
            Assert.That((float)worn.GrassHeightMm, Is.EqualTo(30f), "Grass on a worn (not bald) cell keeps its height.");
            Assert.That(worn.RegrowthNights, Is.EqualTo(0));
        }

        [Test]
        public void Reseed_OnlyShortens()
        {
            int i = Index(0.1f, 0.1f);
            _grid.Cells[i] = new CellState { GrassHeightMm = (half)5f, Health = 60, Damage = 80 };
            _fork.OnUseHeld(ContextAimingAt(0.1f, 0.1f), Dt * 2f);
            Assert.That((float)_grid.Cells[i].GrassHeightMm, Is.EqualTo(5f), "Grass already shorter than new turf stays as it is.");
        }

        [Test]
        public void FinishedCell_GetsHealthFloor_ButNeverLosesHealth()
        {
            SetDamage(0.1f, 0.1f, 20);
            int healthy = Index(0.6f, 0.1f);
            _grid.Cells[healthy] = new CellState { GrassHeightMm = (half)30f, Health = 95, Damage = 10 };
            Hold(ContextAimingAt(0.1f, 0.1f), 1f);

            Assert.That(At(0.1f, 0.1f).Health, Is.EqualTo(70), "Brought to 0 → lifted to the floor.");
            Assert.That(_grid.Cells[healthy].Health, Is.EqualTo(95), "The floor never lowers health.");
            Assert.That(_fork.CellsCompleted, Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void NoAim_WritesNothing()
        {
            SetDamage(0.1f, 0.1f, 60);
            var origin = new Vector3(0.1f, 1.6f, 0.1f);
            var up = new ToolContext(origin, Vector3.forward, new Ray(origin, Vector3.up), _grid, s => _stamps.Add(s));
            Hold(up, 0.5f);
            Assert.That(_fork.HasAim, Is.False);

            // Too far: shallow ray hits the ground ~16 m away, beyond 3.5 m reach.
            var far = new ToolContext(origin, Vector3.forward,
                new Ray(origin, new Vector3(0f, -0.1f, 1f).normalized), _grid, s => _stamps.Add(s));
            Hold(far, 0.5f);
            Assert.That(_fork.HasAim, Is.False);

            Assert.That(At(0.1f, 0.1f).Damage, Is.EqualTo(60));
            Assert.That(_grid.DamageDirty, Is.False);
            Assert.That(_stamps, Is.Empty);
        }

        [Test]
        public void Repair_RelaysTurfOnTheGrid_WithoutStamps()
        {
            SetDamage(0.1f, 0.1f, 80); // bald → re-laid
            SetDamage(0.6f, 0.1f, 30); // worn → no height change
            Hold(ContextAimingAt(0.1f, 0.1f), 0.5f);

            Assert.That((float)At(0.1f, 0.1f).GrassHeightMm, Is.EqualTo(8f).Within(0.01f));
            Assert.That(At(0.1f, 0.1f).RegrowthNights, Is.GreaterThan(0), "The patch picture is drawn from this counter.");
            Assert.That(At(0.6f, 0.1f).RegrowthNights, Is.Zero);
            Assert.That(_stamps, Is.Empty, "Round stamps would show as circles in tall grass.");
        }

        /// <summary>M.10d: whatever flooded the turf (rain or the hose), the fork is the answer.</summary>
        [Test]
        public void Hold_DrainsStandingWater_FastAndOnlyWhereItStands()
        {
            for (int i = 0; i < _grid.Cells.Length; i++)
            {
                CellState c = _grid.Cells[i];
                c.Moisture = 95;
                _grid.Cells[i] = c;
            }
            CellState damp = At(0.75f, 0.25f);
            damp.Moisture = 80;
            _grid.Cells[Index(0.75f, 0.25f)] = damp;
            _grid.ClearMoistureDirty();

            Hold(ContextAimingAt(0f, 0f), 0.6f);

            Assert.That(At(0.25f, 0.25f).Moisture, Is.EqualTo(_definition.drainToMoisture));
            Assert.That(At(1.25f, 0.25f).Moisture, Is.EqualTo(_definition.drainToMoisture), "wider than the repair disc");
            Assert.That(At(0.75f, 0.25f).Moisture, Is.EqualTo(80), "damp turf is left alone");
            Assert.That(At(5.25f, 0.25f).Moisture, Is.EqualTo(95));
            Assert.That(_grid.MoistureDirty, Is.True, "the picture follows");
        }

        [Test]
        public void Repair_MarksDamageDirty()
        {
            SetDamage(0.1f, 0.1f, 40);
            Assert.That(_grid.DamageDirty, Is.False);
            _fork.OnUseHeld(ContextAimingAt(0.1f, 0.1f), Dt * 2f);
            Assert.That(_grid.DamageDirty, Is.True);
        }

        [Test]
        public void AimReadout_FollowsTheAimedCell()
        {
            SetDamage(0.1f, 0.1f, 72);
            _fork.UpdateAim(ContextAimingAt(0.1f, 0.1f));
            Assert.That(_fork.HasAim && _fork.AimCellValid, Is.True);
            Assert.That(_fork.AimCellDamage, Is.EqualTo(72));
            Assert.That(_fork.AimCellHealth, Is.EqualTo(60));
        }

        [TestCase(60)]
        [TestCase(90)]
        public void FullDivot_RepairsInAboutASecond(int damage)
        {
            SetDamage(0.1f, 0.1f, (byte)damage);
            ToolContext ctx = ContextAimingAt(0.1f, 0.1f);
            int frames = 0;
            while (At(0.1f, 0.1f).Damage > 0 && frames < 600)
            {
                _fork.OnUseHeld(ctx, Dt);
                frames++;
            }
            float seconds = frames * Dt;
            TestContext.WriteLine($"damage {damage} repaired in {seconds:0.00} s");
            Assert.That(seconds, Is.InRange(0.5f, 1.5f), "A divot should take about a second (0.7 m / 90 per s).");
            Assert.That(_fork.AimCellCompletedThisFrame, Is.True, "The 'done' cue fires on the frame the aim cell reaches 0.");
        }
    }
}
