using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Pitch;
using Unity.Collections;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>Share of the pitch that is right and the points the card gives for it.</summary>
    public struct AreaMeasure
    {
        public float Share01;
        public float CardScore;

        /// <summary>Whole percent, rounded down: "100" only when nothing is left to do.</summary>
        public int Percent => Mathf.Clamp(Mathf.FloorToInt(Share01 * 100f + 1e-3f), 0, 100);
        /// <summary>Rounded like the card prints it ("{score:0}").</summary>
        public int CardPoints => (int)System.Math.Round((double)CardScore, System.MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Player readout of the held tool (M.10b), pure. Every limit comes from
    /// the active league's standard and every share from PitchInspection — the
    /// measures of the report card itself, nothing is scored twice differently.
    /// </summary>
    public static class ToolReadoutRules
    {
        /// <summary>Low below the window, High above it, Ideal inside (limits included).</summary>
        public static AimState StateFor(float value, float min, float max) =>
            value < min ? AimState.Low : value > max ? AimState.High : AimState.Ideal;

        /// <summary>Whole number that never contradicts the state: 35.3 mm over a 25–35 window reads 36, not 35.</summary>
        public static int ShownValue(float value, AimState state) =>
            state == AimState.High ? Mathf.CeilToInt(value)
            : state == AimState.Low ? Mathf.FloorToInt(value)
            : Mathf.RoundToInt(value);

        /// <summary>Fork: bald above the reseed limit, damaged above the card's limit, else sound.</summary>
        public static AimState DamageState(int damage, int baldAbove, int damagedAbove) =>
            damage > baldAbove ? AimState.High : damage > damagedAbove ? AimState.Low : AimState.Ideal;

        public static AreaMeasure Height(NativeArray<CellState> cells, bool[] mask, in InspectionStandard s)
        {
            HeightBreakdown h = PitchInspection.MeasureHeight(cells, mask, s);
            return new AreaMeasure { Share01 = h.IdealShare01, CardScore = PitchInspection.HeightScore(h, s) };
        }

        public static AreaMeasure Moisture(NativeArray<CellState> cells, bool[] mask, in InspectionStandard s)
        {
            float share = PitchInspection.MeasureMoisture(cells, mask, s);
            return new AreaMeasure { Share01 = share, CardScore = 100f * s.AreaCredit(share) };
        }

        public static AreaMeasure Damage(NativeArray<CellState> cells, bool[] mask, in InspectionStandard s)
        {
            float damaged = PitchInspection.MeasureDamagedRatio(cells, mask, s.DamageCellThreshold);
            return new AreaMeasure { Share01 = 1f - damaged, CardScore = PitchInspection.DamageScore(damaged, s) };
        }

        public static AreaMeasure Lines(PitchGrid grid, LineCoverageTracker tracker, IReadOnlyList<LineStroke> strokes,
            in InspectionStandard s)
        {
            tracker.Sync(strokes);
            float paint = PitchInspection.MeanPaintAt(grid, tracker.CoveredSamples);
            return new AreaMeasure
            {
                Share01 = tracker.Coverage,
                CardScore = PitchInspection.LineScore(tracker.Coverage, tracker.AvgDeviationCm, paint, s),
            };
        }
    }
}
