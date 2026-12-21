using System.Collections.Generic;
using Greenkeeper.Core;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Season rule (M.8.5b, pure): the season ends on the final contract
    /// (no next tier) once its <c>seasonEndMatches</c>-th match is played.
    /// 0 = that contract has no season end.
    /// </summary>
    public static class SeasonRule
    {
        public static bool IsComplete(bool isFinalContract, int seasonEndMatches, int matchesPlayedOnContract) =>
            isFinalContract && seasonEndMatches > 0 && matchesPlayedOnContract >= seasonEndMatches;
    }

    /// <summary>
    /// Season log (M.8.5b): every match of the first season (both tiers),
    /// the promotion day, and whether the season is over and its screen has
    /// been shown. Plain class with no Unity dependency — the save
    /// serializes these fields (SaveSeasonDto). Once complete the log is
    /// frozen: play goes on with the same contract, the card is shown once.
    /// </summary>
    public sealed class SeasonLedger
    {
        private readonly List<SeasonMatchEntry> _matches = new List<SeasonMatchEntry>();

        public IReadOnlyList<SeasonMatchEntry> Matches => _matches;
        public int PromotionDay { get; private set; } = -1;
        public bool Completed { get; private set; }
        public int CompletedDay { get; private set; } = -1;
        /// <summary>Completed, and the season card has not been dismissed yet.</summary>
        public bool ScreenPending { get; private set; }
        /// <summary>Restored from a save that predates the log.</summary>
        public bool PartialLog { get; private set; }

        public void RecordMatch(in SeasonMatchEntry entry)
        {
            if (!Completed)
            {
                _matches.Add(entry);
            }
        }

        public void RecordPromotion(int day)
        {
            if (!Completed && PromotionDay < 0)
            {
                PromotionDay = day;
            }
        }

        /// <summary>Ends the season (once); the card becomes pending. Returns true when this call ended it.</summary>
        public bool Complete(int day)
        {
            if (Completed)
            {
                return false;
            }
            Completed = true;
            CompletedDay = day;
            ScreenPending = true;
            return true;
        }

        public void MarkScreenShown() => ScreenPending = false;

        public float AverageScore
        {
            get
            {
                if (_matches.Count == 0)
                {
                    return 0f;
                }
                float sum = 0f;
                foreach (SeasonMatchEntry m in _matches)
                {
                    sum += m.Score;
                }
                return sum / _matches.Count;
            }
        }

        /// <summary>Best grade of the season (enum order: A+ is lowest); F with no match.</summary>
        public InspectionGrade BestGrade
        {
            get
            {
                InspectionGrade best = InspectionGrade.F;
                foreach (SeasonMatchEntry m in _matches)
                {
                    if (m.Grade < best)
                    {
                        best = m.Grade;
                    }
                }
                return best;
            }
        }

        public int TotalIncome
        {
            get
            {
                int sum = 0;
                foreach (SeasonMatchEntry m in _matches)
                {
                    sum += m.Income;
                }
                return sum;
            }
        }

        public void Restore(IEnumerable<SeasonMatchEntry> matches, int promotionDay, bool completed, int completedDay,
            bool screenPending, bool partialLog)
        {
            _matches.Clear();
            if (matches != null)
            {
                _matches.AddRange(matches);
            }
            PromotionDay = promotionDay;
            Completed = completed;
            CompletedDay = completed ? completedDay : -1;
            ScreenPending = completed && screenPending;
            PartialLog = partialLog;
        }
    }
}
