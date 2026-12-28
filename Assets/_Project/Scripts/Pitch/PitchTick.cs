namespace Greenkeeper.Pitch
{
    /// <summary>
    /// In-day tick math (TDD §3.4, 4 Hz), pure static so EditMode tests call it
    /// directly. A Burst IJobParallelFor wrapper can adopt the same Step
    /// function later without touching the math (TDD risk T3 fallback).
    /// M.10d: the change per cell class (sun, shade, low spot, rain) comes from
    /// <see cref="DayMoisture"/> in whole units.
    /// </summary>
    public static class PitchTick
    {
        /// <param name="moistureDelta">Moisture units (0–100 scale) gained (+) or lost (−) this tick.</param>
        public static CellState Step(in CellState cell, int moistureDelta)
        {
            CellState next = cell;
            next.Moisture = DayMoisture.Apply(cell.Moisture, moistureDelta);
            return next;
        }
    }
}
