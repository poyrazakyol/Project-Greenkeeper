namespace Greenkeeper.Core
{
    /// <summary>
    /// Payload of the contract channels (M.5a): OnContractOffered (career →
    /// contract panel) and OnContractAccepted (panel → match schedule,
    /// inspection league). Plain data in Core so UI and Gameplay share it
    /// without knowing each other's assets. StartDay is stamped on accept.
    /// </summary>
    public struct ContractInfo
    {
        public string ClubName;
        public string LeagueName;
        public int Tier;
        /// <summary>Day the contract was accepted (1-based); 0 while only offered.</summary>
        public int StartDay;
        /// <summary>Days from StartDay to the first match (SeasonCalendarSO).</summary>
        public int FirstMatchOffsetDays;
        /// <summary>Days between matches (SeasonCalendarSO).</summary>
        public int MatchIntervalDays;
        /// <summary>M.5b: base fee per match in ₺ (ContractSO); paid × the grade multiplier.</summary>
        public int BaseMatchFee;
        /// <summary>M.5b: offer earned by promotion (contract panel title).</summary>
        public bool IsPromotion;
        /// <summary>M.8.5a: the league's ideal height window (player HUD cut line); 0 when unknown.</summary>
        public float IdealCutMinMm;
        public float IdealCutMaxMm;

        public bool IsValid => MatchIntervalDays > 0 && StartDay > 0;
    }
}
