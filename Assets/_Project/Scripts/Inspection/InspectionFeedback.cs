using Greenkeeper.Core;

namespace Greenkeeper.Gameplay
{
    public enum FeedbackBand
    {
        Good = 0,
        Ok = 1,
        Bad = 2,
        /// <summary>The item was not attempted at all (lines: zero coverage).</summary>
        Absent = 3
    }

    /// <summary>
    /// Pure report card assembly: the one-line inspector comment and the
    /// InspectionReport payload. The comment talks about the WEAKEST item
    /// (the card is a teacher, GDD §3.1.5); the line inside the pool is
    /// picked by a hash of (day, item) — deterministic, but varies per day.
    /// </summary>
    public static class InspectionFeedback
    {
        public static FeedbackBand BandFor(InspectionGrade grade)
        {
            if (grade <= InspectionGrade.B)
            {
                return FeedbackBand.Good;
            }
            return grade <= InspectionGrade.D ? FeedbackBand.Ok : FeedbackBand.Bad;
        }

        /// <summary>
        /// "Not attempted" (vs. attempted badly): only the line item has a
        /// meaningful zero — no ideal sample covered by any stroke. The
        /// grid items always measure something, so they never read absent.
        /// </summary>
        public static bool IsAbsent(in InspectionScores scores, InspectionItemKind kind)
        {
            return kind == InspectionItemKind.Lines && scores.Line.Coverage <= 0f;
        }

        private static bool HasLines(string[][] itemPools, int band)
        {
            return band < itemPools.Length && itemPools[band] != null && itemPools[band].Length > 0;
        }

        /// <summary>Index of the lowest-scoring item; ties go to the lowest index.</summary>
        public static int WeakestItem(in InspectionScores scores)
        {
            int weakest = 0;
            float lowest = scores.Get(InspectionItemKind.GrassHeight);
            for (int k = 1; k < PitchInspection.ItemCount; k++)
            {
                float v = scores.Get((InspectionItemKind)k);
                if (v < lowest)
                {
                    lowest = v;
                    weakest = k;
                }
            }
            return weakest;
        }

        /// <param name="pools">[item index][FeedbackBand] → comment lines (may be null/empty).</param>
        public static string Pick(in InspectionScores scores, in InspectionStandard s, string[][][] pools, int day)
        {
            int item = WeakestItem(scores);
            if (pools == null || item >= pools.Length || pools[item] == null)
            {
                return string.Empty;
            }
            InspectionGrade grade = PitchInspection.GradeFor(scores.Get((InspectionItemKind)item), s);
            int band = (int)BandFor(grade);
            if (IsAbsent(scores, (InspectionItemKind)item) && HasLines(pools[item], (int)FeedbackBand.Absent))
            {
                band = (int)FeedbackBand.Absent;
            }
            string[] pool = band < pools[item].Length ? pools[item][band] : null;
            if (pool == null || pool.Length == 0)
            {
                return string.Empty;
            }
            return pool[(int)(Hash((uint)day, (uint)item) % (uint)pool.Length)];
        }

        public static InspectionReport BuildReport(in InspectionScores scores, in InspectionStandard s,
            int day, string leagueName, int tier, string[] displayNames, string[][][] pools)
        {
            var items = new InspectionItemResult[PitchInspection.ItemCount];
            for (int k = 0; k < items.Length; k++)
            {
                var kind = (InspectionItemKind)k;
                float score = scores.Get(kind);
                items[k] = new InspectionItemResult
                {
                    Kind = kind,
                    DisplayName = displayNames != null && k < displayNames.Length ? displayNames[k] : kind.ToString(),
                    Score = score,
                    Grade = PitchInspection.GradeFor(score, s)
                };
            }
            return new InspectionReport
            {
                Day = day,
                LeagueName = leagueName,
                Tier = tier,
                Items = items,
                TotalScore = scores.Total,
                Grade = scores.Grade,
                FeedbackLine = Pick(scores, s, pools, day)
            };
        }

        private static uint Hash(uint day, uint item)
        {
            uint n = day * 2654435761u ^ (item * 2246822519u + 374761393u);
            n ^= n >> 15;
            n *= 2246822519u;
            n ^= n >> 13;
            return n;
        }
    }
}
