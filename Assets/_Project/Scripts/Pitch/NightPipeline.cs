using Greenkeeper.Core;
using Unity.Collections;

namespace Greenkeeper.Pitch
{
    /// <summary>
    /// Pure night core of the day-end pipeline (step 1): neglect erosion, then
    /// growth / moisture / paint fade, with the day seed derived from the
    /// stadium seed and the ended day (TDD §3.4). Shared by DayEndController
    /// and the save/load determinism test so both run the identical code.
    /// UnityEngine-free apart from the grid's NativeArray (EditMode tested).
    /// </summary>
    public static class NightPipeline
    {
        /// <summary>Keeps the erosion jitter stream independent of the growth jitter.</summary>
        public const uint ErosionSeedSalt = 0x7F4A7C15u;

        public static uint DaySeed(uint stadiumSeed, int day) => CombineSeed(stadiumSeed, (uint)day);

        public static uint CombineSeed(uint globalSeed, uint day)
        {
            uint n = globalSeed * 2654435761u ^ (day * 2246822519u + 374761393u);
            n ^= n >> 15;
            return n == 0 ? 1u : n;
        }

        /// <summary>
        /// Runs erosion then growth on <paramref name="cells"/>. The returned
        /// report carries Day and the erosion counts; match fields are left
        /// to the caller.
        /// </summary>
        public static DayReport Run(NativeArray<CellState> cells, int width, int height,
            in ErosionParams erosion, in DayEndParams growth, uint stadiumSeed, int endedDay)
        {
            uint daySeed = DaySeed(stadiumSeed, endedDay);
            // Erosion first: lost health slows tonight's growth (M.6).
            ErosionReport eroded = PitchNeglectErosion.Apply(cells, width, height, erosion, daySeed ^ ErosionSeedSalt);
            DayReport report = PitchDayEndSimulation.Run(cells, growth, daySeed);
            report.Day = endedDay;
            report.CellCount = cells.Length;
            report.ErodedCellCount = eroded.ErodedCellCount;
            report.ErosionSpreadCellCount = eroded.SpreadCellCount;
            return report;
        }
    }
}
