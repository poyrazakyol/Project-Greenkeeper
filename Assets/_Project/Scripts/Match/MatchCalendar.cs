using Greenkeeper.Core;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Pure match schedule (M.5a, TDD §8 "maç günleri sabit işaretli"):
    /// matches fall on StartDay + FirstMatchOffsetDays + k × MatchIntervalDays.
    /// No UnityEngine dependency; EditMode tested (MatchCalendarTests).
    /// </summary>
    public static class MatchCalendar
    {
        /// <summary>First match day of the contract, or −1 without a valid contract.</summary>
        public static int FirstMatchDay(in ContractInfo contract)
        {
            if (!contract.IsValid)
            {
                return -1;
            }
            return contract.StartDay + (contract.FirstMatchOffsetDays < 0 ? 0 : contract.FirstMatchOffsetDays);
        }

        /// <summary>Days from <paramref name="day"/> to the next match: 0 on a match day, −1 without a contract.</summary>
        public static int DaysUntilNextMatch(int day, in ContractInfo contract)
        {
            int first = FirstMatchDay(contract);
            if (first < 0)
            {
                return -1;
            }
            if (day <= first)
            {
                return first - day;
            }
            int since = (day - first) % contract.MatchIntervalDays;
            return since == 0 ? 0 : contract.MatchIntervalDays - since;
        }

        /// <summary>
        /// Matches of this contract played on or before <paramref name="day"/>
        /// (M.8.5b season end). Follows from the calendar alone, so a save
        /// that predates the season log still ends the season on time.
        /// </summary>
        public static int MatchesPlayedThrough(int day, in ContractInfo contract)
        {
            int first = FirstMatchDay(contract);
            if (first < 0 || day < first || contract.MatchIntervalDays <= 0)
            {
                return 0;
            }
            return (day - first) / contract.MatchIntervalDays + 1;
        }

        public static bool IsMatchDay(int day, in ContractInfo contract) =>
            DaysUntilNextMatch(day, contract) == 0;

        /// <summary>Day of the next match on or after <paramref name="day"/>, or −1 without a contract.</summary>
        public static int NextMatchDay(int day, in ContractInfo contract)
        {
            int until = DaysUntilNextMatch(day, contract);
            return until < 0 ? -1 : day + until;
        }
    }
}
