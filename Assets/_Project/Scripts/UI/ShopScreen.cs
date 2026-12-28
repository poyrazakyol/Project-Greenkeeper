using System.Collections.Generic;
using System.Linq;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Shop screen (M.5b, GDD §4.3), UI Toolkit; since M.9-UI an order form
    /// clipped to a board (rows scroll inside the paper). One row
    /// per catalog offer (one upgrade per tool): name, stat description,
    /// price and status. "Satın al" raises OnPurchaseRequested; the economy
    /// answers on OnEconomyChanged, which refreshes balance and rows here.
    /// Opens with [B] during play (only while time runs and no other modal
    /// is open) or from the report card's "Dükkân [B]" button — then the
    /// card hands its modal over, so the morning summary still waits until
    /// the shop closes. Game time stays paused while the shop is open.
    /// M.10b: Esc and [B] close it too (PanelKeyRouter reads the keys).
    /// </summary>
    public sealed class ShopScreen : MonoBehaviour
    {
        [SerializeField] private UIDocument _document;
        [SerializeField] private ShopCatalogSO _catalog;
        [SerializeField] private TimeSystem _timeSystem;
        [SerializeField] private EconomyEventChannelSO _economyChannel;
        [SerializeField] private IntEventChannelSO _purchaseRequestedChannel;
        [SerializeField] private BoolEventChannelSO _uiModalChannel;
        [SerializeField] private PanelKeyRouter _keys;

        private PanelEntry _panel;

        private VisualElement _root;
        private Label _balance;
        private Label _subtitle;
        private Label _message;
        private ScrollView _offerList;
        private Button _close;
        private DocumentReveal _reveal;
        private EconomyDelta _economy;
        private bool _otherModalOpen;
        private bool _pausedByShop;
        private bool _raisingModal;

        public bool IsOpen { get; private set; }

        private void OnEnable()
        {
            if (_economyChannel != null)
            {
                _economyChannel.Subscribe(OnEconomyChanged);
            }
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Subscribe(OnUiModalChanged);
            }
        }

        private void OnDisable()
        {
            if (_economyChannel != null)
            {
                _economyChannel.Unsubscribe(OnEconomyChanged);
            }
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Unsubscribe(OnUiModalChanged);
            }
            if (_close != null)
            {
                _close.clicked -= Close;
            }
            _root = null;
        }

        private void Start()
        {
            Bind();
            if (!IsOpen)
            {
                SetVisible(false);
            }
        }

        private bool Bind()
        {
            if (_root != null)
            {
                return true;
            }
            if (_document == null || _document.rootVisualElement == null)
            {
                return false;
            }
            VisualElement root = _document.rootVisualElement.Q<VisualElement>("shop-root");
            if (root == null)
            {
                return false;
            }
            _root = root;
            _balance = root.Q<Label>("balance");
            _subtitle = root.Q<Label>("subtitle");
            _message = root.Q<Label>("message");
            _offerList = root.Q<ScrollView>("offers");
            _close = root.Q<Button>("close");
            _reveal = new DocumentReveal(root, root.Q<VisualElement>("sheet"), root.Q<VisualElement>("board"));
            if (_close != null)
            {
                _close.clicked += Close;
            }
            _panel = new PanelEntry("shop")
            {
                Root = root,
                DefaultFocus = () => _close,
                Primary = Close,
                Cancel = Close,
                Shop = Close,
                IsAnimating = () => _reveal.IsPlaying,
                FinishAnimation = _reveal.Finish,
            };
            return true;
        }

        private void OnUiModalChanged(bool open)
        {
            if (!_raisingModal && !IsOpen)
            {
                _otherModalOpen = open;
            }
        }

        private void OnEconomyChanged(EconomyDelta delta)
        {
            _economy = delta;
            if (!IsOpen)
            {
                return;
            }
            if (delta.Reason == EconomyChangeReason.Purchase)
            {
                _message.text = PurchaseMessage(delta);
                _message.EnableInClassList("ink--red", delta.LastPurchase != PurchaseResult.Ok);
            }
            Refresh();
        }

        /// <summary>[B] during play: only over running time, never over another modal.</summary>
        public void TryOpen()
        {
            if (!_otherModalOpen && _timeSystem != null && !_timeSystem.Paused)
            {
                Open(handedOver: false);
            }
        }

        /// <summary>
        /// Report card "Dükkân [B]": the card closes without releasing its
        /// modal; the shop takes it over and releases it on close.
        /// </summary>
        public void OpenFromReportCard()
        {
            Open(handedOver: true);
        }

        private void Open(bool handedOver)
        {
            if (IsOpen || !Bind())
            {
                return;
            }
            IsOpen = true;
            _message.text = "";
            _message.RemoveFromClassList("ink--red");
            if (_timeSystem != null && !_timeSystem.Paused)
            {
                _timeSystem.Paused = true;
                _pausedByShop = true;
            }
            Refresh();
            SetVisible(true);
            _reveal?.Play(null, null, null);
            if (_keys != null)
            {
                _keys.Open(_panel);
            }
            if (!handedOver)
            {
                RaiseModal(true);
            }
        }

        private void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            IsOpen = false;
            if (_keys != null)
            {
                _keys.Close(_panel);
            }
            _reveal?.Finish();
            SetVisible(false);
            if (_pausedByShop && _timeSystem != null)
            {
                _timeSystem.Paused = false;
            }
            _pausedByShop = false;
            _otherModalOpen = false;
            RaiseModal(false);
        }

        private void RaiseModal(bool open)
        {
            if (_uiModalChannel == null)
            {
                return;
            }
            _raisingModal = true;
            _uiModalChannel.Raise(open);
            _raisingModal = false;
        }

        private void Refresh()
        {
            int tier = Mathf.Max(1, _economy.Tier);
            _balance.text = Money.Format(_economy.Balance);
            _subtitle.text = $"Kademe {tier} · Üst modeller sırayla açılır";
            if (_offerList == null)
            {
                return;
            }
            Vector2 scroll = _offerList.scrollOffset;
            _offerList.contentContainer.Clear();
            if (_catalog == null)
            {
                return;
            }
            var states = new PurchaseResult[_catalog.Count];
            for (int i = 0; i < states.Length; i++)
            {
                states[i] = StateOf(i, tier);
            }
            foreach (int i in Order(states))
            {
                _offerList.contentContainer.Add(states[i] == PurchaseResult.AlreadyOwned ? BuildOwnedRow(i) : BuildRow(i, states[i]));
            }
            // A purchase rebuilds the rows; the list stays where it was.
            _offerList.schedule.Execute(() => _offerList.scrollOffset = scroll);
        }

        private PurchaseResult StateOf(int index, int tier)
        {
            ShopCatalogSO.Offer offer = _catalog.Get(index);
            bool owned = index < 31 && (_economy.OwnedMask & (1 << index)) != 0;
            int requires = offer.requiresOffer;
            bool previousOwned = requires < 0 || (_economy.OwnedMask & (1 << requires)) != 0;
            return ShopRules.Evaluate(_economy.Balance, ShopCatalogSO.PriceOf(offer.upgrade),
                ShopCatalogSO.UnlockTierOf(offer.upgrade), tier, owned, offer.upgrade != null, previousOwned);
        }

        /// <summary>
        /// Rows from top to bottom: what can be bought now, what only lacks the
        /// money, what needs something else first, and what is owned.
        /// </summary>
        public static int[] Order(IReadOnlyList<PurchaseResult> states)
        {
            int Rank(PurchaseResult s) => s == PurchaseResult.Ok ? 0
                : s == PurchaseResult.InsufficientFunds ? 1
                : s == PurchaseResult.NeedsPrevious ? 2
                : s == PurchaseResult.AlreadyOwned ? 4 : 3;
            return Enumerable.Range(0, states.Count).OrderBy(i => Rank(states[i])).ToArray(); // stable: catalog order inside a group
        }

        /// <summary>One short line: the name and its stamp.</summary>
        private VisualElement BuildOwnedRow(int index)
        {
            var row = new VisualElement();
            row.AddToClassList("offer-row");
            row.AddToClassList("offer-row--owned");
            var name = new Label(_catalog.Get(index).displayName);
            name.AddToClassList("offer-name");
            row.Add(name);
            var stamp = new Label("ALINDI");
            stamp.AddToClassList("stamp-box");
            stamp.AddToClassList("offer-owned");
            row.Add(stamp);
            return row;
        }

        private VisualElement BuildRow(int index, PurchaseResult state)
        {
            ShopCatalogSO.Offer offer = _catalog.Get(index);
            int price = ShopCatalogSO.PriceOf(offer.upgrade);
            int unlockTier = ShopCatalogSO.UnlockTierOf(offer.upgrade);

            var row = new VisualElement();
            row.AddToClassList("offer-row");

            var text = new VisualElement();
            text.AddToClassList("offer-text");
            var name = new Label(offer.displayName);
            name.AddToClassList("offer-name");
            text.Add(name);
            var desc = new Label(offer.description);
            desc.AddToClassList("offer-desc");
            text.Add(desc);
            row.Add(text);

            var priceLabel = new Label(Money.Format(price));
            priceLabel.AddToClassList("offer-price");
            row.Add(priceLabel);
            var status = new Label(StatusText(state, unlockTier));
            status.AddToClassList("ink");
            status.AddToClassList("offer-status");
            status.AddToClassList(state == PurchaseResult.Ok
                ? "grade--good"
                : state == PurchaseResult.InsufficientFunds ? "grade--warn" : "offer-status--locked");
            row.Add(status);
            var buy = new Button(() => RequestPurchase(index)) { text = "SATIN AL", name = $"buy-{index}" };
            buy.AddToClassList("offer-buy");
            buy.SetEnabled(state == PurchaseResult.Ok);
            row.Add(buy);
            return row;
        }

        private void RequestPurchase(int index)
        {
            if (_purchaseRequestedChannel != null)
            {
                _purchaseRequestedChannel.Raise(index);
            }
        }

        private static string StatusText(PurchaseResult state, int unlockTier)
        {
            switch (state)
            {
                case PurchaseResult.Ok: return "Alınabilir";
                case PurchaseResult.Locked: return $"Kilitli · Kademe {unlockTier}";
                case PurchaseResult.InsufficientFunds: return "Yetersiz bakiye";
                case PurchaseResult.NeedsPrevious: return "Önce alt modeli";
                default: return "—";
            }
        }

        private string PurchaseMessage(in EconomyDelta delta)
        {
            ShopCatalogSO.Offer offer = _catalog != null ? _catalog.Get(delta.PurchaseOfferIndex) : null;
            string name = offer != null ? offer.displayName : "?";
            switch (delta.LastPurchase)
            {
                case PurchaseResult.Ok: return $"Satın alındı: {name} ({Money.FormatSigned(delta.Change)})";
                case PurchaseResult.InsufficientFunds: return $"Bakiye yetmiyor: {name}";
                case PurchaseResult.AlreadyOwned: return $"Zaten sahipsin: {name}";
                case PurchaseResult.Locked: return $"Henüz kilitli: {name}";
                case PurchaseResult.NeedsPrevious: return $"Önce alt modeli gerekiyor: {name}";
                default: return "";
            }
        }

        private void SetVisible(bool visible)
        {
            if (_root != null)
            {
                _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }
    }
}
