using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Contract flow (M.5a, GDD §4.4, IDEAS 2026-06-12 "sözleşme kabul + ilk
    /// maç akışı"). At game start it offers the initial contract: game time
    /// stops and OnContractOffered opens the contract panel. The panel
    /// re-raises the payload on OnContractAccepted; this controller then
    /// records the active contract and resumes time. The match schedule, the
    /// inspection league and the economy listen on the same channel.
    /// StartDay is stamped at offer time — time is paused while the panel is
    /// open, so it equals the acceptance day.
    ///
    /// M.5b promotion: the economy queues the next tier's offer
    /// (QueueOffer); it is shown once time runs again — after the report
    /// card and the morning summary have closed — so the modals never stack.
    /// </summary>
    public sealed class ContractController : MonoBehaviour
    {
        [SerializeField] private TimeSystem _timeSystem;
        [SerializeField] private ContractSO _initialContract;
        [SerializeField] private ContractEventChannelSO _offeredChannel;
        [SerializeField] private ContractEventChannelSO _acceptedChannel;

        [Tooltip("Editor-only shortcut for quick play tests: skips the contract panel and accepts the initial contract at start. No effect in builds.")]
        [SerializeField] private bool _autoAcceptInEditor;

        private bool _awaitingAcceptance;
        private ContractSO _offeredContract;
        private ContractSO _queuedContract;
        private bool _queuedIsPromotion;

        public bool HasContract { get; private set; }
        public ContractInfo Active { get; private set; }
        /// <summary>M.5b: the accepted contract asset (fee, multipliers, promotion rule).</summary>
        public ContractSO ActiveContract { get; private set; }
        public bool HasQueuedOffer => _queuedContract != null;

        private bool AutoAccept
        {
            get
            {
#if UNITY_EDITOR
                return _autoAcceptInEditor && Application.isEditor;
#else
                return false;
#endif
            }
        }

        private void OnEnable()
        {
            if (_acceptedChannel != null)
            {
                _acceptedChannel.Subscribe(OnAccepted);
            }
        }

        private void OnDisable()
        {
            if (_acceptedChannel != null)
            {
                _acceptedChannel.Unsubscribe(OnAccepted);
            }
        }

        private void Start()
        {
            // M.8 Continue: the save restored the contract before this Start.
            if (_initialContract != null && !HasContract)
            {
                Offer(_initialContract);
            }
        }

        /// <summary>M.8 save: the promotion offer waiting for running time, if any.</summary>
        public ContractSO QueuedContract => _queuedContract;
        public bool QueuedIsPromotion => _queuedIsPromotion;

        /// <summary>
        /// M.8 load (before Start): reinstates the accepted contract with its
        /// original StartDay and announces it on OnContractAccepted so the
        /// match schedule, inspection league and economy rebuild from it — the
        /// same path as a real acceptance. A queued promotion offer is kept
        /// and shows once time runs, as it would have.
        /// </summary>
        public void Restore(ContractSO active, int startDay, bool isPromotion, ContractSO queued, bool queuedIsPromotion)
        {
            if (active == null)
            {
                return;
            }
            ContractInfo info = active.ToInfo(startDay, isPromotion);
            _awaitingAcceptance = false;
            _offeredContract = active;
            Active = info;
            ActiveContract = active;
            HasContract = true;
            _queuedContract = queued;
            _queuedIsPromotion = queuedIsPromotion;
            _acceptedChannel.Raise(info);
        }

        private void Update()
        {
            // A queued (promotion) offer waits for running time: the report
            // card / shop / morning summary all keep time paused.
            if (_queuedContract != null && !_awaitingAcceptance && !_timeSystem.Paused)
            {
                ContractSO next = _queuedContract;
                bool promotion = _queuedIsPromotion;
                _queuedContract = null;
                Offer(next, promotion);
            }
        }

        /// <summary>Queues an offer to show once time runs again (M.5b promotion).</summary>
        public void QueueOffer(ContractSO contract, bool isPromotion)
        {
            if (contract == null)
            {
                return;
            }
            _queuedContract = contract;
            _queuedIsPromotion = isPromotion;
        }

        public void Offer(ContractSO contract, bool isPromotion = false)
        {
            ContractInfo info = contract.ToInfo(_timeSystem.CurrentDay, isPromotion);
            _awaitingAcceptance = true;
            _offeredContract = contract;
            if (AutoAccept && !isPromotion)
            {
                Debug.Log("[Contract] autoAcceptInEditor: contract panel skipped.");
                _acceptedChannel.Raise(info);
                return;
            }
            _timeSystem.Paused = true;
            _offeredChannel.Raise(info);
        }

        private void OnAccepted(ContractInfo info)
        {
            if (!_awaitingAcceptance)
            {
                return;
            }
            _awaitingAcceptance = false;
            Active = info;
            ActiveContract = _offeredContract;
            HasContract = true;
            _timeSystem.Paused = false;
        }
    }
}
