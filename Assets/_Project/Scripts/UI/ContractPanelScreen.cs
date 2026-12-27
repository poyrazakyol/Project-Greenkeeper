using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Contract offer screen (M.5a), UI Toolkit; M.9-UI contract paper with signatures. Opens on
    /// OnContractOffered: club, league, match calendar. "Kabul et" (or Enter)
    /// closes it and re-raises the offer on OnContractAccepted. Modal while
    /// open (OnUiModalChanged): player input suspended, cursor free.
    /// M.5b: fee row (base fee × grade multiplier); promotion offers are
    /// titled "TERFİ TEKLİFİ".
    /// M.9-UI: a maintenance contract on the clipboard (ART_DIRECTION §7.1).
    /// The terms are written in on entrance; "Kabul et" first draws the
    /// player's signature on the "Saha sorumlusu" line (~0.4 s), then the
    /// panel closes and the offer is accepted exactly as before — only that
    /// short delay is new, and a second accept during it is ignored. Enter
    /// during the entrance or the signature finishes it first.
    /// M.10b: Esc does nothing here — an offer cannot be declined, and there is
    /// no season without a contract; the panel says so.
    /// </summary>
    public sealed class ContractPanelScreen : MonoBehaviour
    {
        [SerializeField] private UIDocument _document;
        [SerializeField] private ContractEventChannelSO _offeredChannel;
        [SerializeField] private ContractEventChannelSO _acceptedChannel;
        [SerializeField] private BoolEventChannelSO _uiModalChannel;
        [Tooltip("M.9-UI: seconds the player's signature takes before the panel closes.")]
        [SerializeField] private float _signSeconds = 0.4f;
        [SerializeField] private PanelKeyRouter _keys;

        private PanelEntry _panel;
        private VisualElement _root;
        private Label _club;
        private Label _league;
        private Label _schedule;
        private Label _firstMatch;
        private Label _duty;
        private Label _title;
        private Label _fee;
        private Button _accept;
        private Label _inspection;
        private SignatureElement _clubSignature;
        private SignatureElement _playerSignature;
        private DocumentReveal _reveal;
        private readonly List<VisualElement> _inkLines = new List<VisualElement>();
        private IVisualElementScheduledItem _signTick;
        private float _signStart;
        private bool _signing;
        private ContractInfo _pending;

        public bool IsOpen { get; private set; }
        public bool IsAnimating => (_reveal != null && _reveal.IsPlaying) || _signing;
        public bool IsSigning => _signing;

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
            _inspection = root.Q<Label>("inspection");
            _clubSignature = root.Q<SignatureElement>("club-signature");
            _playerSignature = root.Q<SignatureElement>("player-signature");
            _reveal = new DocumentReveal(root, root.Q<VisualElement>("sheet"), root.Q<VisualElement>("board"));
            foreach (Label l in new[] { _club, _league, _schedule, _firstMatch, _fee, _inspection })
            {
                DocumentReveal.AddCover(l);
            }
            _accept = root.Q<Button>("accept");
            if (_accept != null)
            {
                _accept.clicked += Accept;
            }
            _panel = new PanelEntry("contract")
            {
                Root = root,
                DefaultFocus = () => _accept,
                Primary = Accept,
                IsAnimating = () => IsAnimating,
                FinishAnimation = FinishAnimation,
            };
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
            _title.text = offer.IsPromotion ? "TERFİ SÖZLEŞMESİ" : "SÖZLEŞME TEKLİFİ";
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

            if (_clubSignature != null)
            {
                _clubSignature.SeedText = offer.ClubName;
                _clubSignature.Progress01 = 1f;
            }
            if (_playerSignature != null)
            {
                _playerSignature.Progress01 = 0f;
            }
            _signing = false;

            IsOpen = true;
            SetVisible(true);
            _inkLines.Clear();
            _inkLines.AddRange(new VisualElement[] { _club, _league, _schedule, _firstMatch, _fee, _inspection });
            _reveal.Play(_inkLines, null, null);
            if (_keys != null)
            {
                _keys.Open(_panel);
            }
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Raise(true);
            }
        }

        /// <summary>M.9-UI: the first Enter during an animation only finishes it.</summary>
        private void FinishAnimation()
        {
            if (_signing)
            {
                CompleteAccept();
            }
            else
            {
                _reveal.Finish();
            }
        }

        /// <summary>"Kabul et": sign first, then accept (button clicks act at once).</summary>
        private void Accept()
        {
            if (!IsOpen || _signing)
            {
                return;
            }
            _reveal?.Finish();
            if (_playerSignature == null || _signSeconds <= 0f)
            {
                CompleteAccept();
                return;
            }
            _signing = true;
            _accept?.Blur(); // Enter during the signature goes to FinishAnimation
            _signStart = Time.realtimeSinceStartup;
            _playerSignature.Progress01 = 0f;
            _signTick = _playerSignature.schedule.Execute(SignStep).Every(16);
        }

        private void SignStep()
        {
            if (!_signing)
            {
                return;
            }
            float t = (Time.realtimeSinceStartup - _signStart) / _signSeconds;
            _playerSignature.Progress01 = t;
            if (t >= 1f)
            {
                CompleteAccept();
            }
        }

        /// <summary>The M.5a accept: hide, release the modal, raise OnContractAccepted.</summary>
        private void CompleteAccept()
        {
            if (!IsOpen)
            {
                return;
            }
            _signTick?.Pause();
            _signTick = null;
            _signing = false;
            if (_playerSignature != null)
            {
                _playerSignature.Progress01 = 1f;
            }
            IsOpen = false;
            if (_keys != null)
            {
                _keys.Close(_panel);
            }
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
