using Greenkeeper.Core;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Club contract (TDD §5.3 ContractSO; 📌 brought forward from M.7: club,
    /// league standard and match calendar at M.5a; base fee, grade multiplier
    /// curve and promotion at M.5b). Club names are generic and fictional.
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Contract", fileName = "Contract_Tier1_Amateur")]
    public sealed class ContractSO : ScriptableObject
    {
        public string clubName = "Yeşilvadi Amatör SK";
        public LeagueStandardSO league;
        public SeasonCalendarSO calendar;

        [Header("Pay (M.5b, GDD §4.4: base fee × report-card multiplier)")]
        [Tooltip("₺ per match, paid after the pre-match inspection.")]
        public int baseMatchFee = 1000;
        [Tooltip("Multiplier per grade, index = InspectionGrade: A+, A, B, C, D, F.")]
        public float[] gradeMultipliers = { 1.5f, 1.25f, 1f, 0.5f, 0.2f, 0f };

        [Header("Promotion (M.5b, GDD §4.2)")]
        [Tooltip("Lowest grade that keeps the promotion streak.")]
        public InspectionGrade promotionMinGrade = InspectionGrade.B;
        [Tooltip("Matches in a row at promotionMinGrade or better.")]
        public int promotionMatchesRequired = 3;
        [Tooltip("Offer earned by promotion. Empty = top of the MVP career (no promotion).")]
        public ContractSO nextContract;

        [Header("Season end (M.8.5b)")]
        [Tooltip("Final contract only (no next tier): the first season ends once this many of its matches are played " +
                 "and the season report card opens. 0 = no season end on this contract.")]
        [Min(0)] public int seasonEndMatches;

        public int Tier => league != null ? league.tier : 1;

        /// <summary>Offer payload; StartDay is stamped by the contract controller.</summary>
        public ContractInfo ToInfo(int startDay, bool isPromotion = false)
        {
            return new ContractInfo
            {
                ClubName = clubName,
                LeagueName = league != null ? league.leagueName : "",
                Tier = Tier,
                StartDay = startDay,
                FirstMatchOffsetDays = calendar != null ? calendar.firstMatchOffsetDays : 2,
                MatchIntervalDays = calendar != null ? calendar.matchIntervalDays : 3,
                BaseMatchFee = baseMatchFee,
                IsPromotion = isPromotion,
                IdealCutMinMm = league != null ? league.idealHeightMinMm : 0f,
                IdealCutMaxMm = league != null ? league.idealHeightMaxMm : 0f
            };
        }
    }
}
