namespace Greenkeeper.Core
{
    /// <summary>Why a save was taken (M.8).</summary>
    public enum SaveReason
    {
        /// <summary>Day-end pipeline step 3 (TDD §8).</summary>
        DayEnd,
        /// <summary>Pause menu "Kaydet ve Ana Menü" / "Kaydet ve çık" (M.8b).</summary>
        Menu,
        /// <summary>Debug key (SaveHud).</summary>
        Debug
    }

    /// <summary>
    /// Payload of OnSaveCompleted (M.8): raised on the main thread once the
    /// background write finished (or failed). Plain data so UI and Debug
    /// read it without knowing the save system.
    /// </summary>
    public struct SaveOutcome
    {
        public bool Success;
        public SaveReason Reason;
        /// <summary>Player-facing Turkish message on failure, empty on success.</summary>
        public string Error;
        public int Day;
        /// <summary>Main-thread stall: state gather + GPU readback.</summary>
        public double CaptureMs;
        /// <summary>Worker thread: encode + compress + atomic write.</summary>
        public double WriteMs;
        public long FileBytes;
        public int GridBytes;
        public int StrokeBytes;
        public int GpuBytes;
        public int StateBytes;
        public bool IncludedGrassDetail;
    }
}
