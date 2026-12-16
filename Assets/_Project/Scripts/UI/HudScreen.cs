using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Player HUD (M.5b), UI Toolkit, bottom right: balance, active contract and
    /// the shop key. Listens on OnEconomyChanged (balance + a short "+1.250 ₺"
    /// flash on a change) and OnContractAccepted. Not a debug HUD — the F6
    /// debug toggle does not hide it.
    /// </summary>
    public sealed class HudScreen : MonoBehaviour
    {
        [SerializeField] private UIDocument _document;
        [SerializeField] private EconomyEventChannelSO _economyChannel;
        [SerializeField] private ContractEventChannelSO _contractAcceptedChannel;
        [Tooltip("M.6 polish: repair progress while the divot fork is equipped.")]
        [SerializeField] private RepairProgressEventChannelSO _repairProgressChannel;
        [Tooltip("Seconds the balance change stays visible.")]
        [SerializeField] private float _changeFlashSeconds = 4f;
        [Tooltip("Seconds \"Saha onarıldı!\" stays visible after the last bald spot is repaired.")]
        [SerializeField] private float _repairDoneSeconds = 4f;

        private Label _balance;
        private Label _change;
        private Label _contract;
        private VisualElement _repairBox;
        private Label _repairProgress;
        private Label _repairDone;
        private float _repairDoneHideTime = -1f;
        private float _changeHideTime;
        private EconomyDelta _economy;
        private ContractInfo _contractInfo;
        private bool _hasContract;

        /// <summary>Text currently shown, for verification drivers.</summary>
        public string BalanceText => _balance != null ? _balance.text : "";
        public string ContractText => _contract != null ? _contract.text : "";
        public string RepairText => _repairProgress != null ? _repairProgress.text : "";
        public bool RepairShown => _repairBox != null && _repairBox.ClassListContains("hud-repair-box--shown");
        public bool RepairDoneShown => _repairDone != null && _repairDone.ClassListContains("hud-repair-done--shown");

        private void OnEnable()
        {
            if (_economyChannel != null)
            {
                _economyChannel.Subscribe(OnEconomyChanged);
            }
            if (_contractAcceptedChannel != null)
            {
                _contractAcceptedChannel.Subscribe(OnContractAccepted);
            }
            if (_repairProgressChannel != null)
            {
                _repairProgressChannel.Subscribe(OnRepairProgress);
            }
        }

        private void OnDisable()
        {
            if (_economyChannel != null)
            {
                _economyChannel.Unsubscribe(OnEconomyChanged);
            }
            if (_contractAcceptedChannel != null)
            {
                _contractAcceptedChannel.Unsubscribe(OnContractAccepted);
            }
            if (_repairProgressChannel != null)
            {
                _repairProgressChannel.Unsubscribe(OnRepairProgress);
            }
            _balance = null;
        }

        private void Start()
        {
            Bind();
            Refresh();
        }

        private bool Bind()
        {
            if (_balance != null)
            {
                return true;
            }
            if (_document == null || _document.rootVisualElement == null)
            {
                return false;
            }
            VisualElement root = _document.rootVisualElement.Q<VisualElement>("hud-root");
            if (root == null)
            {
                return false;
            }
            _balance = root.Q<Label>("balance");
            _change = root.Q<Label>("change");
            _contract = root.Q<Label>("contract");
            _repairBox = root.Q<VisualElement>("repair-box");
            _repairProgress = root.Q<Label>("repair-progress");
            _repairDone = root.Q<Label>("repair-done");
            _change.text = "";
            return true;
        }

        private void OnEconomyChanged(EconomyDelta delta)
        {
            _economy = delta;
            if (delta.Change != 0 && Bind())
            {
                _change.text = Money.FormatSigned(delta.Change);
                _change.EnableInClassList("hud-change--spend", delta.Change < 0);
                _changeHideTime = Time.unscaledTime + _changeFlashSeconds;
            }
            Refresh();
        }

        private void OnRepairProgress(RepairProgress progress)
        {
            if (!Bind() || _repairBox == null)
            {
                return;
            }
            _repairBox.EnableInClassList("hud-repair-box--shown", progress.Active);
            if (!progress.Active)
            {
                return;
            }
            int percent = UnityEngine.Mathf.FloorToInt(progress.Progress01 * 100f);
            _repairProgress.text = $"Saha onarımı %{percent} · Kalan kel nokta: {progress.BaldSpots}";
            if (progress.JustCompleted)
            {
                _repairDone.EnableInClassList("hud-repair-done--shown", true);
                _repairDoneHideTime = Time.unscaledTime + _repairDoneSeconds;
            }
        }

        private void OnContractAccepted(ContractInfo info)
        {
            _contractInfo = info;
            _hasContract = true;
            Refresh();
        }

        private void Update()
        {
            if (_change != null && _change.text.Length > 0 && Time.unscaledTime >= _changeHideTime)
            {
                _change.text = "";
            }
            if (_repairDoneHideTime >= 0f && Time.unscaledTime >= _repairDoneHideTime)
            {
                _repairDoneHideTime = -1f;
                _repairDone?.EnableInClassList("hud-repair-done--shown", false);
            }
        }

        private void Refresh()
        {
            if (!Bind())
            {
                return;
            }
            _balance.text = Money.Format(_economy.Balance);
            _contract.text = _hasContract
                ? $"Kademe {_contractInfo.Tier} · {_contractInfo.ClubName}"
                : "Sözleşme yok";
        }
    }
}
