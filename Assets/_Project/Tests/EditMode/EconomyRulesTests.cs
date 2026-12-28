using Greenkeeper.Core;
using Greenkeeper.Gameplay;
using NUnit.Framework;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.5b pure economy rules: match income (base × grade multiplier),
    /// promotion streak, shop purchase checks and the ledger that combines
    /// them. No Unity objects involved.
    /// </summary>
    public class EconomyRulesTests
    {
        private static readonly float[] Multipliers = { 1.5f, 1.25f, 1f, 0.5f, 0.2f, 0f };

        // --- Match income ---

        [TestCase(InspectionGrade.APlus, 1500)]
        [TestCase(InspectionGrade.A, 1250)]
        [TestCase(InspectionGrade.B, 1000)]
        [TestCase(InspectionGrade.C, 500)]
        [TestCase(InspectionGrade.D, 200)]
        [TestCase(InspectionGrade.F, 0)]
        public void Income_IsBaseTimesGradeMultiplier(InspectionGrade grade, int expected)
        {
            float m = MatchIncome.MultiplierFor(Multipliers, grade);
            Assert.AreEqual(expected, MatchIncome.Compute(1000, m));
        }

        [Test]
        public void Income_RoundsToNearestLira()
        {
            Assert.AreEqual(1666, MatchIncome.Compute(1333, 1.25f)); // 1666.25 → down
            Assert.AreEqual(1668, MatchIncome.Compute(1334, 1.25f)); // 1667.5 → away from zero
            Assert.AreEqual(3, MatchIncome.Compute(5, 0.5f));          // 2.5 → away from zero
        }

        [Test]
        public void Income_NeverNegative()
        {
            Assert.AreEqual(0, MatchIncome.Compute(-1000, 1.5f));
            Assert.AreEqual(0, MatchIncome.Compute(1000, -1f));
            Assert.AreEqual(0f, MatchIncome.MultiplierFor(new[] { -2f }, InspectionGrade.APlus));
        }

        [Test]
        public void Multiplier_MissingTableOrEntryPaysZero()
        {
            Assert.AreEqual(0f, MatchIncome.MultiplierFor(null, InspectionGrade.A));
            Assert.AreEqual(0f, MatchIncome.MultiplierFor(new[] { 1.5f }, InspectionGrade.B));
        }

        // --- Promotion ---

        [Test]
        public void Streak_BOrBetterAdvances_CResets()
        {
            int s = 0;
            s = PromotionRule.NextStreak(s, InspectionGrade.A, InspectionGrade.B);
            s = PromotionRule.NextStreak(s, InspectionGrade.B, InspectionGrade.B);
            Assert.AreEqual(2, s);
            s = PromotionRule.NextStreak(s, InspectionGrade.C, InspectionGrade.B);
            Assert.AreEqual(0, s);
            s = PromotionRule.NextStreak(s, InspectionGrade.APlus, InspectionGrade.B);
            Assert.AreEqual(1, s);
        }

        [Test]
        public void Promotion_EarnedOnlyOnTheMatchThatReachesN()
        {
            Assert.IsFalse(PromotionRule.IsEarned(1, 2, 3, true));
            Assert.IsTrue(PromotionRule.IsEarned(2, 3, 3, true));
            Assert.IsFalse(PromotionRule.IsEarned(3, 4, 3, true), "no repeat offer after the streak passed N");
        }

        [Test]
        public void Promotion_NeverWithoutNextContractOrRequirement()
        {
            Assert.IsFalse(PromotionRule.IsEarned(2, 3, 3, false));
            Assert.IsFalse(PromotionRule.IsEarned(0, 1, 0, true));
        }

        // --- Shop rules ---

        [Test]
        public void Shop_ReportsReasonsInFixedOrder()
        {
            Assert.AreEqual(PurchaseResult.InvalidOffer, ShopRules.Evaluate(0, 100, 2, 1, true, false));
            Assert.AreEqual(PurchaseResult.AlreadyOwned, ShopRules.Evaluate(0, 100, 2, 1, true, true));
            Assert.AreEqual(PurchaseResult.Locked, ShopRules.Evaluate(0, 100, 2, 1, false, true));
            Assert.AreEqual(PurchaseResult.InsufficientFunds, ShopRules.Evaluate(99, 100, 1, 1, false, true));
            Assert.AreEqual(PurchaseResult.Ok, ShopRules.Evaluate(100, 100, 1, 1, false, true));
            Assert.AreEqual(PurchaseResult.Ok, ShopRules.Evaluate(100, 100, 1, 2, false, true), "higher tier unlocks lower items");
            Assert.AreEqual(PurchaseResult.NeedsPrevious, ShopRules.Evaluate(100, 100, 1, 1, false, true, previousOwned: false));
            Assert.AreEqual(PurchaseResult.Locked, ShopRules.Evaluate(100, 100, 2, 1, false, true, previousOwned: false), "the tier is told first");
        }

        // --- Ledger ---

        [Test]
        public void Ledger_SettleMatch_PaysAndAdvancesStreak()
        {
            var ledger = new EconomyLedger();
            MatchSettlement s = ledger.SettleMatch(InspectionGrade.A, 1000, Multipliers, InspectionGrade.B, 3, true);
            Assert.AreEqual(1250, s.Income);
            Assert.AreEqual(1.25f, s.Multiplier, 1e-6f);
            Assert.AreEqual(1250, ledger.Balance);
            Assert.AreEqual(1, ledger.Streak);
            Assert.IsFalse(s.PromotionEarned);
        }

        [Test]
        public void Ledger_ThreeBMatchesInARow_EarnPromotionOnce()
        {
            var ledger = new EconomyLedger();
            bool[] earned = new bool[4];
            InspectionGrade[] grades = { InspectionGrade.B, InspectionGrade.A, InspectionGrade.APlus, InspectionGrade.A };
            for (int i = 0; i < grades.Length; i++)
            {
                earned[i] = ledger.SettleMatch(grades[i], 1000, Multipliers, InspectionGrade.B, 3, true).PromotionEarned;
            }
            CollectionAssert.AreEqual(new[] { false, false, true, false }, earned);
            Assert.AreEqual(1000 + 1250 + 1500 + 1250, ledger.Balance);
        }

        [Test]
        public void Ledger_CBreaksTheStreak()
        {
            var ledger = new EconomyLedger();
            ledger.SettleMatch(InspectionGrade.A, 1000, Multipliers, InspectionGrade.B, 3, true);
            ledger.SettleMatch(InspectionGrade.A, 1000, Multipliers, InspectionGrade.B, 3, true);
            MatchSettlement s = ledger.SettleMatch(InspectionGrade.C, 1000, Multipliers, InspectionGrade.B, 3, true);
            Assert.AreEqual(0, s.Streak);
            Assert.IsFalse(s.PromotionEarned);
            Assert.AreEqual(1250 + 1250 + 500, ledger.Balance, "a C still pays, just less");
        }

        [Test]
        public void Ledger_NewContractResetsStreak()
        {
            var ledger = new EconomyLedger();
            ledger.SettleMatch(InspectionGrade.A, 1000, Multipliers, InspectionGrade.B, 3, true);
            ledger.ResetStreak();
            Assert.AreEqual(0, ledger.Streak);
            Assert.AreEqual(1250, ledger.Balance, "balance survives a contract change");
        }

        [Test]
        public void Ledger_Purchase_DeductsAndMarksOwned()
        {
            var ledger = new EconomyLedger(3000);
            Assert.AreEqual(PurchaseResult.Ok, ledger.TryPurchase(1, 3, 1500, 1, 1));
            Assert.AreEqual(1500, ledger.Balance);
            Assert.IsTrue(ledger.Owns(1));
            Assert.IsFalse(ledger.Owns(0));
            Assert.AreEqual(0b010, ledger.OwnedMask);
        }

        [Test]
        public void Ledger_FailedPurchases_ChangeNothing()
        {
            var ledger = new EconomyLedger(1000);
            Assert.AreEqual(PurchaseResult.InsufficientFunds, ledger.TryPurchase(0, 3, 2500, 1, 1));
            Assert.AreEqual(PurchaseResult.Locked, ledger.TryPurchase(0, 3, 500, 2, 1));
            Assert.AreEqual(PurchaseResult.InvalidOffer, ledger.TryPurchase(3, 3, 0, 1, 1));
            Assert.AreEqual(PurchaseResult.InvalidOffer, ledger.TryPurchase(-1, 3, 0, 1, 1));
            Assert.AreEqual(1000, ledger.Balance);
            Assert.AreEqual(0, ledger.OwnedMask);

            Assert.AreEqual(PurchaseResult.Ok, ledger.TryPurchase(2, 3, 1000, 1, 1));
            Assert.AreEqual(PurchaseResult.AlreadyOwned, ledger.TryPurchase(2, 3, 0, 1, 1));
            Assert.AreEqual(PurchaseResult.NeedsPrevious, ledger.TryPurchase(0, 3, 0, 1, 1, requiredOffer: 1), "offer 1 is not owned");
            Assert.AreEqual(0, ledger.Balance);
        }

        [Test]
        public void Ledger_SameInputSequence_SameState()
        {
            EconomyLedger Run()
            {
                var l = new EconomyLedger();
                l.SettleMatch(InspectionGrade.A, 1000, Multipliers, InspectionGrade.B, 3, true);
                l.SettleMatch(InspectionGrade.B, 1000, Multipliers, InspectionGrade.B, 3, true);
                l.TryPurchase(2, 3, 1000, 1, 1);
                l.AddDebug(500);
                l.SettleMatch(InspectionGrade.D, 1000, Multipliers, InspectionGrade.B, 3, true);
                return l;
            }
            EconomyLedger a = Run();
            EconomyLedger b = Run();
            Assert.AreEqual(a.Balance, b.Balance);
            Assert.AreEqual(a.Streak, b.Streak);
            Assert.AreEqual(a.OwnedMask, b.OwnedMask);
            Assert.AreEqual(1250 + 1000 - 1000 + 500 + 200, a.Balance);
        }

        [Test]
        public void Ledger_DebugMoneyNeverGoesNegative()
        {
            var ledger = new EconomyLedger(100);
            ledger.AddDebug(-500);
            Assert.AreEqual(0, ledger.Balance);
        }
    }
}
