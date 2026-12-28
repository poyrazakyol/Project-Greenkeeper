using System.Collections;
using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Morning summary card (TDD §8, pipeline step 5 — first real UI
    /// component): listens on OnDayEnded, shows the night report and holds
    /// game time until dismissed. OnGUI-based for M.1; since M.9-UI a taped
    /// note in UI Toolkit (lines from the pure MorningSummaryText, unchanged).
    /// M.4: waits behind any modal screen (the report card) and ignores the
    /// key press that closed it, so one Enter does not dismiss both cards.
    /// M.5a: reports last night's match (OnMatchFinished) and the schedule —
    /// "Maç: N gün sonra", or a match-day warning (M.9-UI: its own red note).
    /// M.5b: match income and balance (OnEconomyChanged), and a red-ink
    /// promotion line when the streak earned the next tier's offer.
    /// M.10b: Enter, E or Esc; the first press while the notes still drop in
    /// only puts them down, the next one starts the day.
    /// M.10d: a new career gets a note on its first morning too, right after
    /// the contract is signed (weather, first match, cutting rule).
    /// </summary>
    public sealed class MorningSummaryPanel : MonoBehaviour
    {
        [Tooltip("M.9-UI: UIDocument with MorningSummary.uxml.")]
        [SerializeField] private UIDocument _document;
        [SerializeField] private DayEndedEventChannelSO _dayEndedChannel;
        [SerializeField] private TimeSystem _timeSystem;
        [Tooltip("Modal screen open/closed (M.4 report card). Optional.")]
        [SerializeField] private BoolEventChannelSO _uiModalChannel;
        [Tooltip("M.5a: last match's damage report. Optional.")]
        [SerializeField] private MatchFinishedEventChannelSO _matchFinishedChannel;
        [Tooltip("M.5b: match income + promotion. Optional.")]
        [SerializeField] private EconomyEventChannelSO _economyChannel;
        [Tooltip("M.10d: today's weather and event, tomorrow's forecast.")]
        [SerializeField] private DayConditionsEventChannelSO _dayConditionsChannel;
        [Header("First morning (M.10d)")]
        [Tooltip("Only a real offer leads to the first note; a load accepts without one.")]
        [SerializeField] private ContractEventChannelSO _contractOfferedChannel;
        [SerializeField] private ContractEventChannelSO _contractAcceptedChannel;
        [SerializeField] private PanelKeyRouter _keys;

        // Second note's delay plus the USS transition (.note, 0.25 s).
        private const float DropInSeconds = 0.45f;

        private PanelEntry _panel;
        private float _dropInEnd;
        private DayReport _report;
        private MatchDamageReport _match;
        private bool _hasMatch;
        private EconomyDelta _income;
        private bool _hasIncome;
        private DayConditions _conditions;
        private bool _hasConditions;
        private bool _visible;
        private bool _firstOffer;
        private bool _firstDay;
        private ContractInfo _firstContract;
        private bool _modalOpen;
        private VisualElement _root;
        private VisualElement _note;
        private VisualElement _matchNote;
        private Label _title;
        private Label _matchText;
        private Label _footer;
        private VisualElement _lines;
        private VisualElement _extraLines;
        private bool _shown;

        /// <summary>The note is on screen (CLI verification).</summary>
        public bool IsShowing => _shown;

        private void OnEnable()
        {
            if (_dayEndedChannel != null)
            {
                _dayEndedChannel.Subscribe(OnDayEnded);
            }
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Subscribe(OnUiModalChanged);
            }
            if (_matchFinishedChannel != null)
            {
                _matchFinishedChannel.Subscribe(OnMatchFinished);
            }
            if (_economyChannel != null)
            {
                _economyChannel.Subscribe(OnEconomyChanged);
            }
            if (_dayConditionsChannel != null)
            {
                _dayConditionsChannel.Subscribe(OnDayConditions);
            }
            if (_contractOfferedChannel != null && _contractAcceptedChannel != null)
            {
                _contractOfferedChannel.Subscribe(OnContractOffered);
                _contractAcceptedChannel.Subscribe(OnContractAccepted);
            }
        }

        private void OnDisable()
        {
            if (_dayEndedChannel != null)
            {
                _dayEndedChannel.Unsubscribe(OnDayEnded);
            }
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Unsubscribe(OnUiModalChanged);
            }
            if (_matchFinishedChannel != null)
            {
                _matchFinishedChannel.Unsubscribe(OnMatchFinished);
            }
            if (_economyChannel != null)
            {
                _economyChannel.Unsubscribe(OnEconomyChanged);
            }
            if (_dayConditionsChannel != null)
            {
                _dayConditionsChannel.Unsubscribe(OnDayConditions);
            }
            if (_contractOfferedChannel != null && _contractAcceptedChannel != null)
            {
                _contractOfferedChannel.Unsubscribe(OnContractOffered);
                _contractAcceptedChannel.Unsubscribe(OnContractAccepted);
            }
            _root = null;
        }

        private void Start()
        {
            if (Bind() && !_shown)
            {
                _root.style.display = DisplayStyle.None;
            }
            Render();
        }

        private void OnContractOffered(ContractInfo offer) => _firstOffer = !offer.IsPromotion;

        private void OnContractAccepted(ContractInfo contract)
        {
            if (_firstOffer)
            {
                _firstOffer = false;
                _firstContract = contract;
                StartCoroutine(ShowFirstMorning());
            }
        }

        /// <summary>A frame later: signing the contract first lets the time run.</summary>
        private IEnumerator ShowFirstMorning()
        {
            yield return null;
            _firstDay = true;
            _visible = true;
            if (_timeSystem != null)
            {
                _timeSystem.Paused = true;
            }
            Render();
        }

        private void OnDayEnded(DayReport report)
        {
            _firstDay = false;
            _report = report;
            _visible = true;
            Render();
        }

        private void OnMatchFinished(MatchDamageReport report)
        {
            _match = report;
            _hasMatch = true;
            Render();
        }

        private void OnEconomyChanged(EconomyDelta delta)
        {
            if (delta.Reason == EconomyChangeReason.MatchIncome)
            {
                _income = delta;
                _hasIncome = true;
                Render();
            }
        }

        private void OnDayConditions(DayConditions conditions)
        {
            _conditions = conditions;
            _hasConditions = true;
            Render();
        }

        private void OnUiModalChanged(bool open)
        {
            _modalOpen = open;
            Render();
        }

        private void Dismiss()
        {
            _visible = false;
            Render();
            if (_timeSystem != null)
            {
                _timeSystem.Paused = false; // resume the new morning
            }
        }

        private bool DroppingIn => _shown && Time.unscaledTime < _dropInEnd;

        private void FinishDropIn()
        {
            _dropInEnd = 0f;
            _note.AddToClassList("no-anim");
            _matchNote.AddToClassList("no-anim");
            _note.RemoveFromClassList("note--away");
            _matchNote.RemoveFromClassList("note--away");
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
            VisualElement root = _document.rootVisualElement.Q<VisualElement>("morning-root");
            if (root == null)
            {
                return false;
            }
            _root = root;
            root.RegisterCallback<GeometryChangedEvent>(evt =>
                root.EnableInClassList("morning-root--narrow", evt.newRect.width < ScreenFit.NarrowBelow));
            _note = root.Q<VisualElement>("summary-note");
            _matchNote = root.Q<VisualElement>("match-note");
            _title = root.Q<Label>("summary-title");
            _matchText = root.Q<Label>("match-note-text");
            _footer = root.Q<Label>("summary-footer");
            _lines = root.Q<VisualElement>("summary-lines");
            _extraLines = root.Q<VisualElement>("extra-lines");
            _panel = new PanelEntry("morning")
            {
                Root = root,
                Primary = Dismiss,
                Cancel = Dismiss,
                Interact = Dismiss,
                IsAnimating = () => DroppingIn,
                FinishAnimation = FinishDropIn,
                EscapeFinishesAnimation = true,
            };
            return true;
        }

        private static void Fill(VisualElement parent, List<MorningSummaryText.Line> lines)
        {
            parent.Clear();
            foreach (MorningSummaryText.Line line in lines)
            {
                var label = new Label(line.Text);
                label.AddToClassList("morning-line");
                label.EnableInClassList("ink--red", line.Red);
                parent.Add(label);
            }
        }

        /// <summary>
        /// Shown while the summary waits and no modal (report card, shop) is
        /// on top — the same rule the OnGUI panel drew under.
        /// </summary>
        private void Render()
        {
            if (!Bind())
            {
                return;
            }
            bool show = _visible && !_modalOpen;
            if (show)
            {
                MorningSummaryText.Summary s = _firstDay
                    ? MorningSummaryText.FirstDay(_firstContract.StartDay, _firstContract.FirstMatchOffsetDays)
                    : MorningSummaryText.Build(_report, _hasMatch, _match, _hasIncome, _income);
                _title.text = s.Title;
                _footer.text = s.Footer;
                Fill(_lines, s.Lines);
                if (_hasConditions)
                {
                    Fill(_extraLines, DayConditionsText.MorningLines(_conditions, !_firstDay && _report.NextMatchInDays == 0));
                }
                _matchText.text = s.MatchDayNote;
                _matchNote.style.display = s.MatchDayNote.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (show == _shown)
            {
                return;
            }
            _shown = show;
            _root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (_keys != null)
            {
                if (show)
                {
                    _keys.Open(_panel);
                }
                else
                {
                    _keys.Close(_panel);
                }
            }
            if (show)
            {
                _dropInEnd = Time.unscaledTime + DropInSeconds;
                // Taped notes drop in: start lifted, then settle (USS transition).
                _note.AddToClassList("no-anim");
                _matchNote.AddToClassList("no-anim");
                _note.AddToClassList("note--away");
                _matchNote.AddToClassList("note--away");
                _root.schedule.Execute(() =>
                {
                    // Always: after a long frame (end of the day) the drop-in time is
                    // over before this runs, and the note would stay invisible.
                    _note.RemoveFromClassList("no-anim");
                    _matchNote.RemoveFromClassList("no-anim");
                    _note.RemoveFromClassList("note--away");
                }).StartingIn(30);
                _root.schedule.Execute(() => _matchNote.RemoveFromClassList("note--away")).StartingIn(200);
            }
        }
    }
}
