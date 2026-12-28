namespace Greenkeeper.Core
{
    /// <summary>One played match in the season log (M.8.5b).</summary>
    public struct SeasonMatchEntry
    {
        public int Day;
        public int Tier;
        /// <summary>Pre-match inspection total (0–100).</summary>
        public float Score;
        public InspectionGrade Grade;
        /// <summary>Match income paid that day (₺).</summary>
        public int Income;
        /// <summary>Derby (M.10d): the letter limits were higher that day.</summary>
        public bool Derby;
    }

    /// <summary>
    /// Payload of the OnSeasonCompleted channel (M.8.5b): the season report
    /// card. Raised once by the season host (Gameplay) when the final tier's
    /// last season match has been played and time runs again; the season
    /// screen (UI) listens.
    /// </summary>
    public struct SeasonSummary
    {
        public string ClubName;
        public string LeagueName;
        public int Tier;
        /// <summary>Day the season ended (its last match day).</summary>
        public int LastDay;
        /// <summary>Day the promotion was earned, −1 if none was recorded.</summary>
        public int PromotionDay;
        public SeasonMatchEntry[] Matches;
        /// <summary>Mean inspection total over <see cref="Matches"/> (0 with no match).</summary>
        public float AverageScore;
        /// <summary>Season grade: the average through the final league's grade thresholds.</summary>
        public InspectionGrade SeasonGrade;
        public InspectionGrade BestGrade;
        public int TotalIncome;
        /// <summary>The save predates the season log: earlier matches are missing from the card.</summary>
        public bool PartialLog;
        /// <summary>The pitch at the first and the last match (M.10d); empty if none was taken.</summary>
        public SeasonPhoto FirstPhoto;
        public SeasonPhoto LastPhoto;
    }
}
