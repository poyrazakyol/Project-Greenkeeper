namespace Greenkeeper.Core
{
    /// <summary>
    /// Payload of the OnRepairProgress channel (M.6 polish): how much of the
    /// pitch's bald damage the player has repaired today. Raised by the
    /// Gameplay tracker while the divot fork is equipped; the player HUD shows
    /// it and the fork audio plays the completion chime.
    /// </summary>
    public struct RepairProgress
    {
        /// <summary>True while the divot fork is the equipped tool.</summary>
        public bool Active;
        /// <summary>Cells above the reseed (bald) threshold.</summary>
        public int BaldCells;
        /// <summary>Bald spots: 4-connected clusters of bald cells.</summary>
        public int BaldSpots;
        /// <summary>0–1, bald cells repaired relative to the day's worst count (1 when nothing is bald).</summary>
        public float Progress01;
        /// <summary>True on the one update where the last bald spot was repaired.</summary>
        public bool JustCompleted;
    }
}
