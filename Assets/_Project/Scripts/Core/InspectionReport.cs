namespace Greenkeeper.Core
{
    /// <summary>Report card letter grade (GDD §3.1.5: A+ … F). Ordered best → worst.</summary>
    public enum InspectionGrade
    {
        APlus,
        A,
        B,
        C,
        D,
        F
    }

    /// <summary>
    /// Inspection items of the M.4 slice (TDD §6.2, narrowed). The integer
    /// value doubles as the item's index in reports and weight tables.
    /// </summary>
    public enum InspectionItemKind
    {
        GrassHeight = 0,
        Lines = 1,
        Moisture = 2,
        Damage = 3
    }

    public struct InspectionItemResult
    {
        public InspectionItemKind Kind;
        public string DisplayName;
        /// <summary>0–100.</summary>
        public float Score;
        public InspectionGrade Grade;
    }

    /// <summary>
    /// Payload of the OnInspectionCompleted channel (TDD §5.2). Plain data in
    /// Core so UI (report card) and later Economy (M.7) consume it without
    /// knowing the inspection assembly internals.
    /// </summary>
    public struct InspectionReport
    {
        /// <summary>The day that was inspected (1-based).</summary>
        public int Day;
        public string LeagueName;
        public int Tier;
        public InspectionItemResult[] Items;
        /// <summary>Weighted total, 0–100.</summary>
        public float TotalScore;
        public InspectionGrade Grade;
        public string FeedbackLine;
        /// <summary>M.5a: pre-match inspection (the match is played tonight).</summary>
        public bool IsMatchDay;
        /// <summary>M.5a: days from the inspected day to the next match; 0 on a match day, −1 without a contract.</summary>
        public int DaysUntilNextMatch;
        /// <summary>M.5a: club of the active contract (empty without one).</summary>
        public string ClubName;
        /// <summary>M.10d: points added to every letter limit that day (derby); 0 on other days.</summary>
        public float GradeOffset;
    }

    public static class InspectionGradeText
    {
        /// <summary>
        /// Points as every screen prints them: rounded down, because the
        /// letter limits are whole numbers. 74.6 is a C and reads 74; rounded
        /// up it would read "75 C" beside a "75 B".
        /// </summary>
        public static int Points(float score) => (int)System.Math.Floor(score + 1e-4);

        public static string ToLabel(InspectionGrade grade)
        {
            switch (grade)
            {
                case InspectionGrade.APlus: return "A+";
                case InspectionGrade.A: return "A";
                case InspectionGrade.B: return "B";
                case InspectionGrade.C: return "C";
                case InspectionGrade.D: return "D";
                default: return "F";
            }
        }
    }
}
