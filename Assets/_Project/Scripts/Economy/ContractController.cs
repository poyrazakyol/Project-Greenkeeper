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
    /// records the active contract and resumes time. The match schedule and
    /// the inspection league listen on the same channel. StartDay is stamped
    /// at offer time — time is paused while the panel is open, so it equals
    /// the acceptance day. Offer() is reused by M.5b promotion.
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

        public bool HasContract { get; private set; }
        public ContractInfo Active { get; private set; }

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
            if (_initialContract != null)
            {
                Offer(_initialContract);
            }
        }

        public void Offer(ContractSO contract)
        {
            ContractInfo info = contract.ToInfo(_timeSystem.CurrentDay);
            _awaitingAcceptance = true;
            if (AutoAccept)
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
            HasContract = true;
            _timeSystem.Paused = false;
        }
    }
}
