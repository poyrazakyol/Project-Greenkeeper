namespace Greenkeeper.Core
{
    /// <summary>
    /// Payload of the OnDayConditions channel (M.10d): today's plan, the
    /// promise for tomorrow and what today changes in the rules. Raised in the
    /// morning, on load and when the debug panel changes the day.
    /// </summary>
    public struct DayConditions
    {
        public DayPlan Today;
        public DayPlan Tomorrow;
        /// <summary>Training place 0–5 (DayEvents.TrainingZone); −1 without a training.</summary>
        public int TrainingPlaceToday;
        public int TrainingPlaceTomorrow;
        /// <summary>Wet clippings take more room in the basket.</summary>
        public float ClippingsMultiplier;
        /// <summary>Points every grade is harder to reach today (derby).</summary>
        public float GradeOffset;
        /// <summary>Today's match fee multiplier (derby).</summary>
        public float PayMultiplier;
        /// <summary>What a derby would pay (for the forecast).</summary>
        public float DerbyPayMultiplier;
    }
}
