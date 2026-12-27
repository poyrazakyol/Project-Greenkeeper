namespace Greenkeeper.Core
{
    /// <summary>
    /// Payload of the OnDayStatus channel (M.8.5a): the day the player is in,
    /// how far it has run, the match countdown and the dusk warning. Raised by
    /// the day-end pipeline host (Gameplay) a few times per second; the player
    /// HUD's day indicator listens.
    /// </summary>
    public struct DayStatus
    {
        /// <summary>1-based day index.</summary>
        public int Day;
        /// <summary>Normalized time of day, 0 = morning, 1 = end of the evening.</summary>
        public float Time01;
        /// <summary>Days to the next match: 0 on a match day, −1 without a contract.</summary>
        public int DaysUntilMatch;
        public bool IsMatchDay;
        /// <summary>True once the day's remaining game time is under the warning threshold.</summary>
        public bool DuskWarning;
        /// <summary>Game speed step (1, 4, 12); M.10b, shown next to the [T] key.</summary>
        public float TimeScale;
    }
}
