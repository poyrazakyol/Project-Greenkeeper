using System.Collections.Generic;
using Greenkeeper.Pitch;
using Unity.Mathematics;
using UnityEngine;

namespace Greenkeeper.Tools
{
    /// <summary>Per-cell repair rule parameters (from RepairToolDefinitionSO).</summary>
    public struct RepairParams
    {
        public int ReseedAboveDamage;
        public float RegrowHeightMm;
        public byte RegrowthNights;
        public byte HealthFloorOnRepair;
    }

    /// <summary>Outcome of one repair application on one cell.</summary>
    public struct RepairResult
    {
        public CellState Cell;
        /// <summary>Damage actually removed (0 when the cell was already clean).</summary>
        public int Repaired;
        /// <summary>The cell was bald and its turf was re-laid (height pulled down and/or regrowth counter set).</summary>
        public bool Reseeded;
        /// <summary>The logical height went down this call.</summary>
        public bool HeightLowered;
        /// <summary>Damage reached 0 in this call.</summary>
        public bool Completed;
    }

    /// <summary>
    /// Pure divot-fork rule (M.6): removes damage, never below 0; a bald cell
    /// (damage above the reseed threshold) gets short new turf with a
    /// regrowth counter; a cell brought to 0 has its health lifted to the
    /// floor. A clean cell is never touched (repairing good grass does not
    /// cut it). Deterministic, no Unity scene state.
    /// </summary>
    public static class RepairBrush
    {
        public static RepairResult Apply(CellState cell, int amount, in RepairParams p)
        {
            var result = new RepairResult { Cell = cell };
            int damage = cell.Damage;
            if (damage <= 0 || amount <= 0)
            {
                return result;
            }

            if (damage > p.ReseedAboveDamage)
            {
                float height = cell.GrassHeightMm;
                if (height > p.RegrowHeightMm)
                {
                    cell.GrassHeightMm = (half)p.RegrowHeightMm;
                    result.HeightLowered = true;
                }
                if (cell.RegrowthNights != p.RegrowthNights || result.HeightLowered)
                {
                    cell.RegrowthNights = p.RegrowthNights;
                    result.Reseeded = true;
                }
            }

            int after = math.max(0, damage - amount);
            result.Repaired = damage - after;
            cell.Damage = (byte)after;
            if (after == 0)
            {
                result.Completed = true;
                cell.Health = (byte)math.max((int)cell.Health, (int)p.HealthFloorOnRepair);
            }
            result.Cell = cell;
            return result;
        }

        /// <summary>
        /// Spiking a flooded cell lets the water out (M.10d): moisture above
        /// the limit goes down, and once the standing water is gone the soil is
        /// left at the target. Damp turf is not touched. Returns the units removed.
        /// </summary>
        public static int Drain(ref CellState cell, int amount, int aboveMoisture, int toMoisture)
        {
            if (cell.Moisture <= aboveMoisture || amount <= 0)
            {
                return 0;
            }
            int after = cell.Moisture - amount;
            if (after <= aboveMoisture)
            {
                after = math.min(toMoisture, aboveMoisture);
            }
            int removed = cell.Moisture - after;
            cell.Moisture = (byte)after;
            return removed;
        }
    }

    /// <summary>
    /// Divot fork (TDD §4.5, M.6 narrowed scope). The view ray picks a ground
    /// point within reach; while the trigger is held every cell of the disc
    /// around it loses damage at the definition's rate (fractional amounts
    /// accumulate, like the hose). 📌 TDD §4.5 describes a single-click
    /// repair; here it is press-and-hold, so a full divot takes about a second.
    /// CPU first (the authority); visuals follow: Damage/Health reach
    /// RT_GrassState.G/A through the bridge's dirty-flag sync, and re-laid
    /// turf is drawn from the cells' regrowth counters in the same sync
    /// (FreshTurfMap). The fork writes no stamps of its own.
    /// </summary>
    public sealed class RepairTool : ITool
    {
        public ToolDefinitionSO Definition => null; // fork uses RepairToolDefinitionSO
        public RepairToolDefinitionSO RepairDefinition { get; private set; }

        /// <summary>The view ray meets the ground within reach.</summary>
        public bool HasAim { get; private set; }
        public Vector3 AimPoint { get; private set; }
        /// <summary>The aim point lies on the grid (aim cell values are valid).</summary>
        public bool AimCellValid { get; private set; }
        public int AimCellDamage { get; private set; }
        public int AimCellHealth { get; private set; }
        public float AimCellHeightMm { get; private set; }

        /// <summary>Held, aimed, and damage went down this frame (feel/audio signal).</summary>
        public bool RepairedThisFrame { get; private set; }
        /// <summary>Held, aimed, and standing water went down this frame (M.10d).</summary>
        public bool DrainedThisFrame { get; private set; }
        public int AimCellMoisture { get; private set; }
        /// <summary>The aim cell reached 0 this frame ("done" cue).</summary>
        public bool AimCellCompletedThisFrame { get; private set; }
        /// <summary>Trigger held with a valid aim (fork in the ground), whether or not anything is left to repair.</summary>
        public bool IsRepairing { get; private set; }
        public float SmoothedRepairRate01 { get; private set; }
        /// <summary>Cells brought to 0 since construction (debug HUD).</summary>
        public int CellsCompleted { get; private set; }

        private readonly List<Vector2Int> _cellBuffer = new List<Vector2Int>(32);
        private float _repairDebt;
        private float _drainDebt;
        private bool _lastStepRepaired;

        public RepairTool(RepairToolDefinitionSO definition)
        {
            RepairDefinition = definition;
        }

        /// <summary>Swaps the stats in place (shop upgrade, M.10d); listeners keep this instance.</summary>
        public void SetDefinition(RepairToolDefinitionSO definition)
        {
            if (definition != null)
            {
                RepairDefinition = definition;
            }
        }

        public void OnEquip(ToolContext ctx)
        {
            _repairDebt = 0f;
            _drainDebt = 0f;
            UpdateAim(ctx);
        }

        public void OnUseHeld(ToolContext ctx, float dt)
        {
            UpdateAim(ctx);
            RepairedThisFrame = false;
            AimCellCompletedThisFrame = false;
            IsRepairing = HasAim;
            DrainedThisFrame = false;
            if (!HasAim)
            {
                _repairDebt = 0f;
                _drainDebt = 0f;
                _lastStepRepaired = false;
                SmoothedRepairRate01 = Mathf.Lerp(SmoothedRepairRate01, 0f, Mathf.Clamp01(dt / 0.2f));
                return;
            }

            _repairDebt += RepairDefinition.repairRatePerSec * dt;
            int amount = (int)_repairDebt;
            _repairDebt -= amount;
            if (amount > 0)
            {
                // A frame whose fractional share rounds to 0 (high frame rate)
                // keeps the last step's answer, so the signal does not flicker.
                _lastStepRepaired = RepairDisc(ctx, AimPoint, amount) > 0;
            }
            RepairedThisFrame = _lastStepRepaired;

            _drainDebt += RepairDefinition.drainRatePerSec * dt;
            int drain = (int)_drainDebt;
            _drainDebt -= drain;
            if (drain > 0)
            {
                DrainedThisFrame = DrainDisc(ctx.Grid, AimPoint, drain) > 0;
            }

            float target = _lastStepRepaired ? 1f : 0f;
            SmoothedRepairRate01 = Mathf.Lerp(SmoothedRepairRate01, target, Mathf.Clamp01(dt / 0.2f));
            ReadAimCell(ctx.Grid);
        }

        public void OnUseReleased(ToolContext ctx)
        {
            ResetUse();
        }

        public void OnUnequip()
        {
            ResetUse();
        }

        private void ResetUse()
        {
            _repairDebt = 0f;
            _drainDebt = 0f;
            DrainedThisFrame = false;
            _lastStepRepaired = false;
            IsRepairing = false;
            RepairedThisFrame = false;
            AimCellCompletedThisFrame = false;
            SmoothedRepairRate01 = 0f;
        }

        /// <summary>
        /// Refreshes the aim point and the aim cell readout without repairing
        /// (the host calls it every frame while the fork is equipped, for the HUD).
        /// </summary>
        public void UpdateAim(in ToolContext ctx)
        {
            HasAim = TryGroundHit(ctx.LookRay, RepairDefinition.maxRangeM, out Vector3 hit);
            AimPoint = HasAim ? hit : Vector3.zero;
            ReadAimCell(ctx.Grid);
        }

        private void ReadAimCell(PitchGrid grid)
        {
            AimCellValid = HasAim && grid != null && grid.TryWorldToCell(AimPoint, out _, out _);
            if (!AimCellValid)
            {
                return;
            }
            grid.TryWorldToCell(AimPoint, out int x, out int y);
            CellState cell = grid.Cells[grid.IndexOf(x, y)];
            AimCellDamage = cell.Damage;
            AimCellHealth = cell.Health;
            AimCellMoisture = cell.Moisture;
            AimCellHeightMm = cell.GrassHeightMm;
        }

        /// <summary>Projects the view ray onto the ground plane (Y = 0) within range.</summary>
        public static bool TryGroundHit(Ray ray, float maxRangeM, out Vector3 hit)
        {
            hit = default;
            if (ray.direction.y >= -1e-4f)
            {
                return false;
            }
            float t = -ray.origin.y / ray.direction.y;
            if (t < 0f || t > maxRangeM)
            {
                return false;
            }
            hit = ray.origin + ray.direction * t;
            return true;
        }

        /// <summary>Lets the water out of the flooded cells around the fork; returns the moisture removed.</summary>
        private int DrainDisc(PitchGrid grid, Vector3 center, int amount)
        {
            CapsuleCells.Collect(grid, center, center, RepairDefinition.drainRadiusM, _cellBuffer);
            var cells = grid.Cells;
            int total = 0;
            for (int i = 0; i < _cellBuffer.Count; i++)
            {
                int index = grid.IndexOf(_cellBuffer[i].x, _cellBuffer[i].y);
                CellState cell = cells[index];
                int removed = RepairBrush.Drain(ref cell, amount, RepairDefinition.drainAboveMoisture, RepairDefinition.drainToMoisture);
                if (removed > 0)
                {
                    cells[index] = cell;
                    total += removed;
                }
            }
            if (total > 0)
            {
                grid.MarkMoistureDirty();
            }
            return total;
        }

        /// <summary>Applies one repair step to the disc; returns the total damage removed.</summary>
        private int RepairDisc(in ToolContext ctx, Vector3 center, int amount)
        {
            PitchGrid grid = ctx.Grid;
            RepairParams p = RepairDefinition.ToParams();
            CapsuleCells.Collect(grid, center, center, RepairDefinition.repairRadiusM, _cellBuffer);

            bool hasAimCell = grid.TryWorldToCell(center, out int aimX, out int aimY);
            var cells = grid.Cells;
            int total = 0;
            for (int i = 0; i < _cellBuffer.Count; i++)
            {
                Vector2Int c = _cellBuffer[i];
                int index = grid.IndexOf(c.x, c.y);
                RepairResult result = RepairBrush.Apply(cells[index], amount, p);
                if (result.Repaired == 0 && !result.Reseeded)
                {
                    continue;
                }
                cells[index] = result.Cell;
                total += result.Repaired;
                if (result.Completed)
                {
                    CellsCompleted++;
                    if (hasAimCell && c.x == aimX && c.y == aimY)
                    {
                        AimCellCompletedThisFrame = true;
                    }
                }
            }

            if (total > 0)
            {
                grid.MarkDamageDirty();
            }
            return total;
        }
    }
}
