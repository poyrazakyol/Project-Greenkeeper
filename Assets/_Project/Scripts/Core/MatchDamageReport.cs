namespace Greenkeeper.Core
{
    /// <summary>
    /// Payload of the OnMatchFinished channel (TDD §5.2, M.5a): what the
    /// simulated match did to the pitch. Produced by the pure match damage
    /// generator; shown on the next morning card and the debug HUD.
    /// </summary>
    public struct MatchDamageReport
    {
        /// <summary>The match day (1-based).</summary>
        public int Day;
        public int DivotCount;
        /// <summary>In-pitch cells whose damage rose this match.</summary>
        public int DamagedCellCount;
        /// <summary>In-pitch cells above the visual bald threshold after the match.</summary>
        public int BaldCellCount;
        /// <summary>Mean damage added per in-pitch cell (0–100 scale).</summary>
        public float AddedDamageAvg;
        /// <summary>Mean wet-ground multiplier over the pitch (1 = no boost).</summary>
        public float WetBoostAvg;
        /// <summary>Mean long-grass multiplier over the pitch (1 = no boost).</summary>
        public float LongGrassBoostAvg;
        /// <summary>Fraction of in-pitch cells above the visual bald threshold.</summary>
        public float BaldRatio;
    }
}
