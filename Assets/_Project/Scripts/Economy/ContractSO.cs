using Greenkeeper.Core;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Club contract (TDD §5.3 ContractSO; 📌 brought forward from M.7 to
    /// M.5a with the minimum fields: club, league standard, match calendar).
    /// Fee and grade multiplier arrive with M.5b's economy. Club names are
    /// generic and fictional.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Contract", fileName = "Contract_Tier1_Amateur")]
    public sealed class ContractSO : ScriptableObject
    {
        public string clubName = "Yeşilvadi Amatör SK";
        public LeagueStandardSO league;
        public SeasonCalendarSO calendar;

        /// <summary>Offer payload; StartDay is stamped by the contract controller.</summary>
        public ContractInfo ToInfo(int startDay)
        {
            return new ContractInfo
            {
                ClubName = clubName,
                LeagueName = league != null ? league.leagueName : "",
                Tier = league != null ? league.tier : 1,
                StartDay = startDay,
                FirstMatchOffsetDays = calendar != null ? calendar.firstMatchOffsetDays : 2,
                MatchIntervalDays = calendar != null ? calendar.matchIntervalDays : 3
            };
        }
    }
}
