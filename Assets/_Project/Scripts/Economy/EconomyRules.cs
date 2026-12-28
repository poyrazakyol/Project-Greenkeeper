using System;
using Greenkeeper.Core;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Match income (GDD §4.1/§4.4, M.5b): base fee × report-card multiplier.
    /// Pure: whole ₺, rounded to nearest, never negative.
    /// </summary>
    public static class MatchIncome
    {
        /// <summary>Multiplier for a grade from a per-grade table (index = InspectionGrade); missing entries pay 0.</summary>
        public static float MultiplierFor(float[] gradeMultipliers, InspectionGrade grade)
        {
            int i = (int)grade;
            if (gradeMultipliers == null || i < 0 || i >= gradeMultipliers.Length)
            {
                return 0f;
            }
            return Math.Max(0f, gradeMultipliers[i]);
        }

        public static int Compute(int baseFee, float multiplier)
        {
            if (baseFee <= 0 || multiplier <= 0f)
            {
                return 0;
            }
            return (int)Math.Round(baseFee * (double)multiplier, MidpointRounding.AwayFromZero);
        }
    }

    /// <summary>
    /// Promotion rule (GDD §4.2, M.5b): N matches in a row at minGrade or
    /// better earn the next tier's contract offer. Grades are ordered best →
    /// worst, so "at least B" is (int)grade &lt;= (int)B.
    /// </summary>
    public static class PromotionRule
    {
        public static bool Meets(InspectionGrade grade, InspectionGrade minGrade)
        {
            return (int)grade <= (int)minGrade;
        }

        public static int NextStreak(int streak, InspectionGrade grade, InspectionGrade minGrade)
        {
            return Meets(grade, minGrade) ? Math.Max(0, streak) + 1 : 0;
        }

        /// <summary>True only on the match that reaches the requirement (no repeat offers).</summary>
        public static bool IsEarned(int previousStreak, int newStreak, int required, bool hasNextContract)
        {
            return hasNextContract && required > 0 && previousStreak < required && newStreak >= required;
        }
    }

    /// <summary>Shop purchase rule (M.5b). Checks in a fixed order so the reported reason is stable.</summary>
    public static class ShopRules
    {
        public static PurchaseResult Evaluate(int balance, int price, int unlockTier, int currentTier, bool owned, bool validOffer,
            bool previousOwned = true)
        {
            if (!validOffer)
            {
                return PurchaseResult.InvalidOffer;
            }
            if (owned)
            {
                return PurchaseResult.AlreadyOwned;
            }
            if (currentTier < unlockTier)
            {
                return PurchaseResult.Locked;
            }
            if (!previousOwned)
            {
                return PurchaseResult.NeedsPrevious;
            }
            if (balance < price)
            {
                return PurchaseResult.InsufficientFunds;
            }
            return PurchaseResult.Ok;
        }
    }

    /// <summary>Result of settling one match.</summary>
    public struct MatchSettlement
    {
        public int Income;
        public float Multiplier;
        public int Streak;
        public bool PromotionEarned;
    }

    /// <summary>
    /// Economy state (M.5b): balance, promotion streak, owned shop offers.
    /// Plain class with no Unity dependency — the M.8 save serializes these
    /// three fields as they are.
    /// </summary>
    public sealed class EconomyLedger
    {
        public int Balance { get; private set; }
        public int Streak { get; private set; }
        public int OwnedMask { get; private set; }

        public EconomyLedger(int startingBalance = 0)
        {
            Balance = Math.Max(0, startingBalance);
        }

        public bool Owns(int offerIndex)
        {
            return offerIndex >= 0 && offerIndex < 31 && (OwnedMask & (1 << offerIndex)) != 0;
        }

        public MatchSettlement SettleMatch(
            InspectionGrade grade, int baseFee, float[] gradeMultipliers,
            InspectionGrade promotionMinGrade, int promotionRequired, bool hasNextContract)
        {
            float multiplier = MatchIncome.MultiplierFor(gradeMultipliers, grade);
            int income = MatchIncome.Compute(baseFee, multiplier);
            int previous = Streak;
            Streak = PromotionRule.NextStreak(Streak, grade, promotionMinGrade);
            Balance += income;
            return new MatchSettlement
            {
                Income = income,
                Multiplier = multiplier,
                Streak = Streak,
                PromotionEarned = PromotionRule.IsEarned(previous, Streak, promotionRequired, hasNextContract)
            };
        }

        public PurchaseResult TryPurchase(int offerIndex, int offerCount, int price, int unlockTier, int currentTier,
            int requiredOffer = -1)
        {
            bool valid = offerIndex >= 0 && offerIndex < offerCount && offerIndex < 31;
            PurchaseResult result = ShopRules.Evaluate(
                Balance, Math.Max(0, price), unlockTier, currentTier, valid && Owns(offerIndex), valid,
                requiredOffer < 0 || Owns(requiredOffer));
            if (result == PurchaseResult.Ok)
            {
                Balance -= Math.Max(0, price);
                OwnedMask |= 1 << offerIndex;
            }
            return result;
        }

        /// <summary>M.8 load: puts the saved book back verbatim (values as saved, clamped to sane ranges).</summary>
        public void Restore(int balance, int streak, int ownedMask)
        {
            Balance = Math.Max(0, balance);
            Streak = Math.Max(0, streak);
            OwnedMask = ownedMask & 0x7FFFFFFF;
        }

        public void ResetStreak()
        {
            Streak = 0;
        }

        public void AddDebug(int amount)
        {
            Balance = Math.Max(0, Balance + amount);
        }
    }
}
