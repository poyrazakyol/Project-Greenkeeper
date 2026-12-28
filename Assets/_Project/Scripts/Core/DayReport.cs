namespace Greenkeeper.Core
{
    /// <summary>
    /// Payload of the OnDayEnded channel (TDD §5.2): plain-data night summary
    /// shown on the morning card ("Gece: çim +1.2 mm uzadı, 3 bölge kurudu").
    /// Lives in Core so every assembly can consume it; produced by the pitch
    /// day-end simulation, stamped with the day by the pipeline orchestrator.
    /// </summary>
    public struct DayReport
    {
        /// <summary>The day that just ended (1-based).</summary>
        public int Day;

        public float AverageGrowthMm;
        public int DriedCellCount;
        /// <summary>All cells, so the counts can be told as a share of the pitch.</summary>
        public int CellCount;
        public float AverageMoistureDelta;

        /// <summary>
        /// M.5a: days from the NEW morning (Day + 1) to the next match; 0 =
        /// today is match day, −1 = no contract. Stamped by the orchestrator.
        /// </summary>
        public int NextMatchInDays;

        /// <summary>M.5a: a match was played on <see cref="Day"/> (its report arrived on OnMatchFinished).</summary>
        public bool MatchPlayed;

        /// <summary>M.6: unrepaired damaged cells that grew overnight (neglect erosion).</summary>
        public int ErodedCellCount;

        /// <summary>M.6: cells newly damaged by erosion spreading from a neighbour.</summary>
        public int ErosionSpreadCellCount;
    }
}
