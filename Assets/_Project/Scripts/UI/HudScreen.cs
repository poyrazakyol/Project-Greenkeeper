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
        [Tooltip("Seconds the balance change stays visible.")]
        [SerializeField] private float _changeFlashSeconds = 4f;

        private Label _balance;
        private Label _change;
        private Label _contract;
        private float _changeHideTime;
        private EconomyDelta _economy;
        private ContractInfo _contractInfo;
        private bool _hasContract;

        /// <summary>Text currently shown, for verification drivers.</summary>
        public string BalanceText => _balance != null ? _balance.text : "";
        public string ContractText => _contract != null ? _contract.text : "";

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
