using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Economy host (M.5b, GDD §4.1/§4.2/§4.4, TDD §5.2 "Inspection →
    /// Economy"). Caches the latest inspection report from
    /// OnInspectionCompleted; on a match day the day-end pipeline's step 2
    /// (SettleDay) pays base fee × grade multiplier and advances the
    /// promotion streak. Reaching the streak queues the next tier's contract
    /// offer on the ContractController (same Economy subsystem — direct
    /// reference). Shop purchases arrive on OnPurchaseRequested; a bought
    /// upgrade goes to the tool host on OnToolUpgraded. Every change is
    /// published as a full snapshot on OnEconomyChanged. No daily costs.
    /// </summary>
    public sealed class EconomyController : MonoBehaviour
    {
        [SerializeField] private ContractController _contracts;
        [SerializeField] private ShopCatalogSO _catalog;
        [SerializeField] private GradeEventChannelSO _inspectionChannel;
        [SerializeField] private ContractEventChannelSO _contractAcceptedChannel;
        [SerializeField] private EconomyEventChannelSO _economyChannel;
        [SerializeField] private IntEventChannelSO _purchaseRequestedChannel;
        [SerializeField] private ToolUpgradeEventChannelSO _toolUpgradedChannel;
        [Tooltip("M.8.5b: the season log records each settled match (same Economy subsystem). Optional.")]
        [SerializeField] private SeasonController _season;
        [Tooltip("M.10d: a derby pays more.")]
        [SerializeField] private DayConditionsEventChannelSO _dayConditionsChannel;

        private readonly EconomyLedger _ledger = new EconomyLedger();
        private InspectionReport _lastReport;
        private bool _hasReport;
        private bool _refreshPending;
        private ContractInfo _contractInfo;
        private bool _promotionQueued;
        private float _payMultiplier = 1f;

        public EconomyLedger Ledger => _ledger;
        public ShopCatalogSO Catalog => _catalog;
        public EconomyDelta LastDelta { get; private set; }
        public bool HasIncome { get; private set; }
        public EconomyDelta LastIncome { get; private set; }

        private void OnEnable()
        {
            if (_inspectionChannel != null)
            {
                _inspectionChannel.Subscribe(OnInspectionCompleted);
            }
            if (_contractAcceptedChannel != null)
            {
                _contractAcceptedChannel.Subscribe(OnContractAccepted);
            }
            if (_purchaseRequestedChannel != null)
            {
                _purchaseRequestedChannel.Subscribe(OnPurchaseRequested);
            }
            if (_dayConditionsChannel != null)
            {
                _dayConditionsChannel.Subscribe(OnDayConditions);
            }
        }

        private void OnDisable()
        {
            if (_inspectionChannel != null)
            {
                _inspectionChannel.Unsubscribe(OnInspectionCompleted);
            }
            if (_contractAcceptedChannel != null)
            {
                _contractAcceptedChannel.Unsubscribe(OnContractAccepted);
            }
            if (_purchaseRequestedChannel != null)
            {
                _purchaseRequestedChannel.Unsubscribe(OnPurchaseRequested);
            }
            if (_dayConditionsChannel != null)
            {
                _dayConditionsChannel.Unsubscribe(OnDayConditions);
            }
        }

        private void OnDayConditions(DayConditions conditions) => _payMultiplier = conditions.PayMultiplier;

        private void Start()
        {
            Publish(EconomyChangeReason.Refresh, 0, 0);
        }

        private void Update()
        {
            // Accept listeners run in subscription order; the contract
            // controller may record the accepted asset after us, so the
            // snapshot (promotion rule) is published a frame later.
            if (_refreshPending)
            {
                _refreshPending = false;
                Publish(EconomyChangeReason.Refresh, 0, 0);
            }
        }

        private void OnInspectionCompleted(InspectionReport report)
        {
            _lastReport = report;
            _hasReport = true;
        }

        private void OnContractAccepted(ContractInfo info)
        {
            _contractInfo = info;
            _ledger.ResetStreak();
            _promotionQueued = false;
            _refreshPending = true;
        }

        /// <summary>
        /// Day-end pipeline step 2 (TDD §8). Pays only for a match played
        /// today — the pre-match inspection's grade sets the multiplier.
        /// </summary>
        public void SettleDay(int endedDay)
        {
            ContractSO contract = _contracts != null ? _contracts.ActiveContract : null;
            if (contract == null || !_hasReport || _lastReport.Day != endedDay || !_lastReport.IsMatchDay)
            {
                return;
            }

            // Still the ended day's conditions: the next day is announced after the rollover.
            int fee = Mathf.RoundToInt(contract.baseMatchFee * _payMultiplier);
            MatchSettlement s = _ledger.SettleMatch(
                _lastReport.Grade, fee, contract.gradeMultipliers,
                contract.promotionMinGrade, contract.promotionMatchesRequired, contract.nextContract != null);

            if (s.PromotionEarned)
            {
                QueuePromotion(contract);
            }
            if (_season != null)
            {
                _season.RecordMatch(endedDay, _lastReport, s.Income, s.PromotionEarned);
            }

            EconomyDelta delta = Snapshot(EconomyChangeReason.MatchIncome, s.Income, endedDay);
            delta.IncomeBaseFee = fee;
            delta.IncomeMultiplier = s.Multiplier;
            delta.IncomeGrade = _lastReport.Grade;
            delta.PromotionEarned = s.PromotionEarned;
            LastIncome = delta;
            HasIncome = true;
            Raise(delta);
        }

        private void OnPurchaseRequested(int offerIndex)
        {
            ShopCatalogSO.Offer offer = _catalog != null ? _catalog.Get(offerIndex) : null;
            int price = offer != null ? ShopCatalogSO.PriceOf(offer.upgrade) : 0;
            int unlockTier = offer != null ? ShopCatalogSO.UnlockTierOf(offer.upgrade) : int.MaxValue;
            int tier = _contracts != null && _contracts.ActiveContract != null ? _contracts.ActiveContract.Tier : 1;

            int before = _ledger.Balance;
            PurchaseResult result = _ledger.TryPurchase(
                offerIndex, offer != null && offer.upgrade != null ? _catalog.Count : 0, price, unlockTier, tier,
                offer != null ? offer.requiresOffer : -1);

            if (result == PurchaseResult.Ok && _toolUpgradedChannel != null)
            {
                _toolUpgradedChannel.Raise(offer.upgrade);
            }

            EconomyDelta delta = Snapshot(EconomyChangeReason.Purchase, _ledger.Balance - before, 0);
            delta.PurchaseOfferIndex = offerIndex;
            delta.LastPurchase = result;
            Raise(delta);
        }

        private void QueuePromotion(ContractSO contract)
        {
            if (_promotionQueued || contract.nextContract == null || _contracts == null)
            {
                return;
            }
            _promotionQueued = true;
            _contracts.QueueOffer(contract.nextContract, true);
        }

        /// <summary>M.8 save: a promotion offer was queued and not yet shown.</summary>
        public bool PromotionQueued => _promotionQueued;

        /// <summary>
        /// M.8 load: restores the book. Call AFTER the contract restore has
        /// been announced (acceptance resets the streak). The snapshot is
        /// published next frame, like after an acceptance.
        /// </summary>
        public void Restore(int balance, int streak, int ownedMask, bool promotionQueued)
        {
            _ledger.Restore(balance, streak, ownedMask);
            _promotionQueued = promotionQueued;
            _refreshPending = true;
        }

        /// <summary>Debug [P] (EconomyHud): adds money.</summary>
        public void DebugAddMoney(int amount)
        {
            int before = _ledger.Balance;
            _ledger.AddDebug(amount);
            Raise(Snapshot(EconomyChangeReason.Debug, _ledger.Balance - before, 0));
        }

        /// <summary>Debug [J] (EconomyHud): queues the promotion offer now.</summary>
        public bool DebugQueuePromotion()
        {
            ContractSO contract = _contracts != null ? _contracts.ActiveContract : null;
            if (contract == null || contract.nextContract == null)
            {
                return false;
            }
            QueuePromotion(contract);
            return _promotionQueued;
        }

        private void Publish(EconomyChangeReason reason, int change, int day)
        {
            Raise(Snapshot(reason, change, day));
        }

        private EconomyDelta Snapshot(EconomyChangeReason reason, int change, int day)
        {
            ContractSO contract = _contracts != null ? _contracts.ActiveContract : null;
            ContractSO next = contract != null ? contract.nextContract : null;
            return new EconomyDelta
            {
                Reason = reason,
                Balance = _ledger.Balance,
                Change = change,
                Day = day,
                PromotionStreak = _ledger.Streak,
                PromotionRequired = next != null ? contract.promotionMatchesRequired : 0,
                PromotionMinGrade = contract != null ? contract.promotionMinGrade : InspectionGrade.B,
                PromotionEarned = false,
                NextClubName = next != null ? next.clubName : "",
                NextTier = next != null ? next.Tier : 0,
                OwnedMask = _ledger.OwnedMask,
                PurchaseOfferIndex = -1,
                LastPurchase = PurchaseResult.None,
                ClubName = contract != null ? contract.clubName : _contractInfo.ClubName,
                Tier = contract != null ? contract.Tier : _contractInfo.Tier
            };
        }

        private void Raise(EconomyDelta delta)
        {
            LastDelta = delta;
            if (_economyChannel != null)
            {
                _economyChannel.Raise(delta);
            }
        }
    }
}
