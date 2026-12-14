using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Contract offer screen (M.5a), UI Toolkit, report card style. Opens on
    /// OnContractOffered: club, league, match calendar. "Kabul et" (or Enter)
    /// closes it and re-raises the offer on OnContractAccepted. Modal while
    /// open (OnUiModalChanged): player input suspended, cursor free.
    /// M.5b: fee row (base fee × grade multiplier); promotion offers are
    /// titled "TERFİ TEKLİFİ".
    /// </summary>
    public sealed class ContractPanelScreen : MonoBehaviour
    {
        [SerializeField] private UIDocument _document;
        [SerializeField] private ContractEventChannelSO _offeredChannel;
        [SerializeField] private ContractEventChannelSO _acceptedChannel;
        [SerializeField] private BoolEventChannelSO _uiModalChannel;

        private VisualElement _root;
        private Label _club;
        private Label _league;
        private Label _schedule;
        private Label _firstMatch;
        private Label _duty;
        private Label _title;
        private Label _fee;
        private Button _accept;
        private ContractInfo _pending;
        private int _shownFrame = -1;

        public bool IsOpen { get; private set; }

        private void OnEnable()
        {
            if (_offeredChannel != null)
            {
                _offeredChannel.Subscribe(Show);
            }
        }

        private void OnDisable()
        {
            if (_offeredChannel != null)
            {
                _offeredChannel.Unsubscribe(Show);
            }
            if (_accept != null)
            {
                _accept.clicked -= Accept;
            }
            _root = null;
        }

        private void Start()
        {
            Bind();
            // The offer may already have arrived from another Start this frame.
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
            VisualElement root = _document.rootVisualElement.Q<VisualElement>("contract-root");
            if (root == null)
            {
                return false;
            }
            _root = root;
            _club = root.Q<Label>("club");
            _league = root.Q<Label>("league");
            _schedule = root.Q<Label>("schedule");
            _firstMatch = root.Q<Label>("first-match");
            _duty = root.Q<Label>("duty");
            _title = root.Q<Label>("title");
            _fee = root.Q<Label>("fee");
            _accept = root.Q<Button>("accept");
            if (_accept != null)
            {
                _accept.clicked += Accept;
            }
            return true;
        }

        private void Show(ContractInfo offer)
        {
            if (!Bind())
            {
                Debug.LogWarning("[ContractPanel] UI document not ready; accepting the offer directly.");
                _acceptedChannel.Raise(offer);
                return;
            }

            _pending = offer;
            // M.5b: promotion offers are titled as such; the fee row shows the pay rule.
            _title.text = offer.IsPromotion ? "TERFİ TEKLİFİ" : "SÖZLEŞME TEKLİFİ";
            _fee.text = offer.BaseMatchFee > 0
                ? $"Maç başı {Money.Format(offer.BaseMatchFee)} × karne çarpanı"
                : "—";
            _club.text = offer.ClubName;
            _league.text = $"{offer.LeagueName} · Kademe {offer.Tier}";
            _schedule.text = offer.MatchIntervalDays == 1
                ? "Her gün maç"
                : $"Her {offer.MatchIntervalDays} günde bir maç";
            int firstDay = offer.StartDay + Mathf.Max(0, offer.FirstMatchOffsetDays);
            int inDays = firstDay - offer.StartDay;
            _firstMatch.text = inDays == 0 ? $"Gün {firstDay} (bugün)" : $"Gün {firstDay} ({inDays} gün sonra)";
            _duty.text = offer.IsPromotion
                ? $"Aynı sahada daha sıkı denetim: Kademe {offer.Tier} standardı. " +
                  "Bakiyen ve aletlerin seninle geliyor."
                : "Sahayı her maça hazırla: biç, çizgileri çek, nemi dengede tut. " +
                  "Denetçi maçtan önce gelir; maç da sahada iz bırakır.";

            _shownFrame = Time.frameCount;
            IsOpen = true;
            SetVisible(true);
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Raise(true);
            }
        }

        private void Update()
        {
            if (!IsOpen || Time.frameCount == _shownFrame)
            {
                return;
            }
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                Accept();
            }
        }

        private void Accept()
        {
            if (!IsOpen)
            {
                return;
            }
            IsOpen = false;
            SetVisible(false);
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Raise(false);
            }
            _acceptedChannel.Raise(_pending);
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
