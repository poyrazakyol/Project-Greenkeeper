namespace Greenkeeper.Core
{
    /// <summary>Why the balance (or economy state) changed.</summary>
    public enum EconomyChangeReason
    {
        /// <summary>State refresh without a money change (contract accepted, start).</summary>
        Refresh,
        MatchIncome,
        Purchase,
        Debug
    }

    /// <summary>Outcome of a shop purchase request (M.5b).</summary>
    public enum PurchaseResult
    {
        None,
        Ok,
        InsufficientFunds,
        AlreadyOwned,
        Locked,
        InvalidOffer,
        /// <summary>The step before this one is not owned yet (M.10d).</summary>
        NeedsPrevious
    }

    /// <summary>
    /// Payload of the OnEconomyChanged channel (TDD §5.1/§5.2, M.5b). Carries
    /// the full economy snapshot after the change, so listeners (HUD, report
    /// card, morning summary, shop) never need the economy assembly.
    /// </summary>
    public struct EconomyDelta
    {
        public EconomyChangeReason Reason;
        /// <summary>Balance after the change, ₺.</summary>
        public int Balance;
        /// <summary>Signed change, ₺ (0 on Refresh or a failed purchase).</summary>
        public int Change;
        /// <summary>Day the change belongs to (match income: the match day).</summary>
        public int Day;

        // Match income breakdown (Reason == MatchIncome).
        public int IncomeBaseFee;
        public float IncomeMultiplier;
        public InspectionGrade IncomeGrade;

        // Promotion state.
        public int PromotionStreak;
        /// <summary>Matches needed in a row; 0 = the contract has no promotion.</summary>
        public int PromotionRequired;
        public InspectionGrade PromotionMinGrade;
        public bool PromotionEarned;
        public string NextClubName;
        public int NextTier;

        // Shop state.
        /// <summary>Bit i set = shop offer i owned.</summary>
        public int OwnedMask;
        public int PurchaseOfferIndex;
        public PurchaseResult LastPurchase;

        // Active contract (for HUD).
        public string ClubName;
        public int Tier;
    }
}
