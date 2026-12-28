using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Player HUD (M.5b), UI Toolkit, bottom right: balance, active contract and
    /// the shop key. Listens on OnEconomyChanged (balance + a short "+1.250 ₺"
    /// flash on a change) and OnContractAccepted. Not a debug HUD — the F6
    /// debug toggle does not hide it.
    /// M.9-UI: world-layer blocks (Docs/ui-ref/hud.png) — club monogram and
    /// day / match countdown top left with a day bar and a time-of-day phase
    /// (no clock), the selected tool's block bottom left (cut height, ideal
    /// window, basket fill), money bottom right; the dusk warning is a taped
    /// note. Hidden while the game stands still: papers, menus and the night
    /// cover it (M.10d). Verification texts keep their M.8.5a wording (DayLine, CutLine).
    /// </summary>
    public sealed class HudScreen : MonoBehaviour
    {
        [SerializeField] private UIDocument _document;
        [SerializeField] private EconomyEventChannelSO _economyChannel;
        [SerializeField] private ContractEventChannelSO _contractAcceptedChannel;
        [Tooltip("M.6 polish: repair progress while the divot fork is equipped.")]
        [SerializeField] private RepairProgressEventChannelSO _repairProgressChannel;
        [Tooltip("M.8.5a: day indicator (day, match countdown, day bar, dusk warning).")]
        [SerializeField] private DayStatusEventChannelSO _dayStatusChannel;
        [Tooltip("M.10d: today's weather and event.")]
        [SerializeField] private DayConditionsEventChannelSO _dayConditionsChannel;
        [Tooltip("M.8.5a: mower cut height while the mower is selected.")]
        [SerializeField] private MowerCutEventChannelSO _mowerCutChannel;
        [Tooltip("M.10b: aimed spot, target window and whole-pitch share of the held tool.")]
        [SerializeField] private ToolReadoutEventChannelSO _toolReadoutChannel;
        [Tooltip("M.10b: the pitch view is shown (Tab held).")]
        [SerializeField] private BoolEventChannelSO _pitchViewChannel;
        [Tooltip("M.10b: progress of the [K] end-day hold.")]
        [SerializeField] private FloatEventChannelSO _endDayHoldChannel;
        [Tooltip("M.10b: progress of the [R] back-to-start hold.")]
        [SerializeField] private FloatEventChannelSO _respawnHoldChannel;
        [Tooltip("M.10c: key hints on / off.")]
        [SerializeField] private SettingsEventChannelSO _settingsChannel;
        [Tooltip("M.10c: key names come from the bindings.")]
        [SerializeField] private InputActionAsset _actions;
        [Header("Hidden behind open panels (M.10d)")]
        [SerializeField] private TimeSystem _timeSystem;
        [SerializeField] private BoolEventChannelSO _uiModalChannel;
        [Tooltip("Seconds the taped note (dusk, first worn turf) stays visible.")]
        [SerializeField] private float _duskBannerSeconds = 6f;
        [Tooltip("Seconds the balance change stays visible.")]
        [SerializeField] private float _changeFlashSeconds = 4f;
        [Tooltip("Seconds \"Saha onarıldı!\" stays visible after the last bald spot is repaired.")]
        [SerializeField] private float _repairDoneSeconds = 4f;

        private VisualElement _root;
        private bool _showHints = true;
        private VisualElement _endDay;
        private VisualElement _hintRow;
        private Label _viewHint;
        private Label _shopHint;
        private Label _balance;
        private Label _change;
        private Label _contract;
        private VisualElement _repairBox;
        private Label _repairProgress;
        private Label _repairSpots;
        private Label _repairDone;
        private Label _toolTab;
        private VisualElement _hoseBox;
        private VisualElement _pressureSteps;
        private Label _hoseFlow;
        private VisualElement _sprinklerBox;
        private Label _sprinklerCount;
        private VisualElement _sprinklerFill;
        private VisualElement _aimRow;
        private Label _aimValue;
        private Label _aimState;
        private Label _aimTarget;
        private Label _toolNote;
        private Label _toolHint;
        private VisualElement _legend;
        private Label _legendLowMark;
        private Label _legendIdealMark;
        private Label _legendLow;
        private Label _legendIdeal;
        private Label _legendHighMark;
        private Label _legendHigh;
        private bool _pitchView;
        private ToolReadout _readout;
        private bool _hasReadout;
        private float _repairDoneHideTime = -1f;
        private Label _dayLine;
        private Label _dayWeather;
        private Label _dayEvent;
        private DayConditions _conditions;
        private bool _hasConditions;
        private Label _matchLine;
        private VisualElement _daySep;
        private Label _dayPhase;
        private Label _daySpeed;
        private Label _endDayText;
        private VisualElement _endDayFill;
        private VisualElement _respawn;
        private VisualElement _respawnFill;
        private Label _clubMark;
        private VisualElement _basketFill;
        private Label _basketText;
        private VisualElement _dayBarFill;
        private Label _duskBanner;
        private VisualElement _duskNote;
        private float _noteHideTime = -1f;
        private bool _noteIsDusk;
        private int _duskBannerDay = -1;
        private VisualElement _cutBox;
        private Label _cutLine;
        private VisualElement _fuelRow;
        private VisualElement _fuelFill;
        private Label _fuelText;
        private Label _fuelNote;
        private Label _cutAdvice;
        private MowerCutInfo _cut;
        private DayStatus _day;
        private bool _hasDay;
        private float _changeHideTime;
        private EconomyDelta _economy;
        private ContractInfo _contractInfo;
        private bool _hasContract;

        /// <summary>Text currently shown, for verification drivers.</summary>
        public string BalanceText => _balance != null ? _balance.text : "";
        public string ContractText => _contract != null ? _contract.text : "";
        public string RepairText => _repairProgress != null ? _repairProgress.text + " · " + _repairSpots.text : "";
        public string ReadoutText => _aimValue != null
            ? $"{_aimValue.text} | {_aimState.text} | {_aimTarget.text} | {_toolNote.text} | {_toolHint.text}"
            : "";
        public bool RepairShown => _repairBox != null && _repairBox.ClassListContains("hud-repair-box--shown");
        public bool RepairDoneShown => _repairDone != null && _repairDone.ClassListContains("hud-repair-done--shown");
        public string DayText => _dayLine != null && _hasDay ? DayIndicatorText.DayLine(_day) : "";
        public string ConditionsText => _dayWeather != null ? _dayWeather.text + " | " + _dayEvent.text : "";
        public string PhaseText => _dayPhase != null ? _dayPhase.text : "";
        public string BasketText => _basketText != null ? _basketText.text : "";
        public bool DayBarDusk => _dayBarFill != null && _dayBarFill.ClassListContains("hud-day-bar-fill--dusk");
        public bool DuskBannerShown => _duskBanner != null && _duskBanner.ClassListContains("hud-dusk-banner--shown");
        public string CutText => _cutLine != null
            ? DayIndicatorText.CutLine(_cut.CutMm, IdealMin, IdealMax)
            : "";
        public string FuelText => _fuelText != null ? _fuelText.text + " | " + _fuelNote.text : "";
        public string SafeCutText => _cutAdvice != null ? _cutAdvice.text : "";
        public bool CutShown => _cutBox != null && _cutBox.ClassListContains("hud-cut-box--shown");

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
            if (_dayStatusChannel != null)
            {
                _dayStatusChannel.Subscribe(OnDayStatus);
            }
            if (_dayConditionsChannel != null)
            {
                _dayConditionsChannel.Subscribe(OnDayConditions);
            }
            if (_mowerCutChannel != null)
            {
                _mowerCutChannel.Subscribe(OnMowerCut);
            }
            if (_toolReadoutChannel != null)
            {
                _toolReadoutChannel.Subscribe(OnToolReadout);
            }
            if (_pitchViewChannel != null)
            {
                _pitchViewChannel.Subscribe(OnPitchView);
            }
            if (_endDayHoldChannel != null)
            {
                _endDayHoldChannel.Subscribe(OnEndDayHold);
            }
            if (_respawnHoldChannel != null)
            {
                _respawnHoldChannel.Subscribe(OnRespawnHold);
            }
            if (_settingsChannel != null)
            {
                _settingsChannel.Subscribe(OnSettings);
            }
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Subscribe(OnUiModal);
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
            if (_dayStatusChannel != null)
            {
                _dayStatusChannel.Unsubscribe(OnDayStatus);
            }
            if (_dayConditionsChannel != null)
            {
                _dayConditionsChannel.Unsubscribe(OnDayConditions);
            }
            if (_mowerCutChannel != null)
            {
                _mowerCutChannel.Unsubscribe(OnMowerCut);
            }
            if (_toolReadoutChannel != null)
            {
                _toolReadoutChannel.Unsubscribe(OnToolReadout);
            }
            if (_pitchViewChannel != null)
            {
                _pitchViewChannel.Unsubscribe(OnPitchView);
            }
            if (_endDayHoldChannel != null)
            {
                _endDayHoldChannel.Unsubscribe(OnEndDayHold);
            }
            if (_respawnHoldChannel != null)
            {
                _respawnHoldChannel.Unsubscribe(OnRespawnHold);
            }
            if (_settingsChannel != null)
            {
                _settingsChannel.Unsubscribe(OnSettings);
            }
            if (_uiModalChannel != null)
            {
                _uiModalChannel.Unsubscribe(OnUiModal);
            }
            _balance = null;
        }

        private void Start()
        {
            Bind();
            RefreshHints();
            Refresh();
            RefreshCut();
            RefreshReadout();
            RefreshConditions();
            if (_hasDay)
            {
                OnDayStatus(_day);
            }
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
            _root = root;
            _balance = root.Q<Label>("balance");
            _change = root.Q<Label>("change");
            _contract = root.Q<Label>("contract");
            _repairBox = root.Q<VisualElement>("repair-box");
            _repairProgress = root.Q<Label>("repair-progress");
            _repairSpots = root.Q<Label>("repair-spots");
            _repairDone = root.Q<Label>("repair-done");
            _toolTab = root.Q<Label>("tool-tab");
            _hoseBox = root.Q<VisualElement>("hose-box");
            _pressureSteps = root.Q<VisualElement>("pressure-steps");
            _hoseFlow = root.Q<Label>("hose-flow");
            _sprinklerBox = root.Q<VisualElement>("sprinkler-box");
            _sprinklerCount = root.Q<Label>("sprinkler-count");
            _sprinklerFill = root.Q<VisualElement>("sprinkler-fill");
            _aimRow = root.Q<VisualElement>("aim-row");
            _aimValue = root.Q<Label>("aim-value");
            _aimState = root.Q<Label>("aim-state");
            _aimTarget = root.Q<Label>("aim-target");
            _toolNote = root.Q<Label>("tool-note");
            _toolHint = root.Q<Label>("tool-hint");
            _legend = root.Q<VisualElement>("view-legend");
            _legendLowMark = root.Q<Label>("legend-low-mark");
            _legendIdealMark = root.Q<Label>("legend-ideal-mark");
            _legendLow = root.Q<Label>("legend-low");
            _legendIdeal = root.Q<Label>("legend-ideal");
            _legendHighMark = root.Q<Label>("legend-high-mark");
            _legendHigh = root.Q<Label>("legend-high");
            _dayLine = root.Q<Label>("day-line");
            _matchLine = root.Q<Label>("match-line");
            _dayWeather = root.Q<Label>("day-weather");
            _dayEvent = root.Q<Label>("day-event");
            _daySep = root.Q<VisualElement>("day-sep");
            _dayPhase = root.Q<Label>("day-phase");
            _daySpeed = root.Q<Label>("day-speed");
            _endDayText = root.Q<Label>("end-day-text");
            _endDayFill = root.Q<VisualElement>("end-day-fill");
            _endDay = root.Q<VisualElement>("end-day");
            _hintRow = root.Q<VisualElement>("tool-hints");
            _viewHint = root.Q<Label>("view-hint");
            _shopHint = root.Q<Label>("hint");
            _viewHint.text = Key("Tablet") + " · SAHAYI GÖSTER";
            _shopHint.text = KeyNames.Shop + " · DÜKKÂN";
            root.Q<Label>("respawn-text").text = Key("Respawn") + " · BAŞA DÖN (BASILI TUT)";
            _respawn = root.Q<VisualElement>("respawn");
            _respawnFill = root.Q<VisualElement>("respawn-fill");
            _clubMark = root.Q<Label>("club-mark");
            _basketFill = root.Q<VisualElement>("basket-fill");
            _basketText = root.Q<Label>("basket-text");
            _dayBarFill = root.Q<VisualElement>("day-bar-fill");
            _duskBanner = root.Q<Label>("dusk-banner");
            _duskNote = root.Q<VisualElement>("dusk-note");
            _cutBox = root.Q<VisualElement>("cut-box");
            _cutLine = root.Q<Label>("cut-line");
            _fuelRow = root.Q<VisualElement>("fuel-row");
            _fuelFill = root.Q<VisualElement>("fuel-fill");
            _fuelText = root.Q<Label>("fuel-text");
            _fuelNote = root.Q<Label>("fuel-note");
            _cutAdvice = root.Q<Label>("cut-advice");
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
            _repairProgress.text = $"ONARIM %{percent}";
            _repairSpots.text = $"KEL NOKTA {progress.BaldSpots}";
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
            RefreshCut();
        }

        /// <summary>
        /// M.10c: without hints only the key names go. Speed, cut height,
        /// basket and the hold bars (while a key is held) stay.
        /// </summary>
        private void OnSettings(GameSettings settings)
        {
            if (_showHints == settings.ShowKeyHints)
            {
                return;
            }
            _showHints = settings.ShowKeyHints;
            RefreshHints();
            RefreshReadout();
            if (_hasDay)
            {
                OnDayStatus(_day);
            }
        }

        private void RefreshHints()
        {
            if (!Bind())
            {
                return;
            }
            DisplayStyle shown = _showHints ? DisplayStyle.Flex : DisplayStyle.None;
            _hintRow.style.display = shown;
            _shopHint.style.display = shown;
            _endDay.style.visibility = _showHints ? StyleKeyword.Null : new StyleEnum<Visibility>(Visibility.Hidden);
        }

        private string Key(string action) => KeyNames.Of(_actions, action);

        /// <summary>Key name of a hint, or empty while hints are off.</summary>
        private string HintKey(string action) => _showHints ? Key(action) : "";

        private string ToolHint() => _readout.Tool == HeldTool.Sprinkler
            ? ToolReadoutText.SprinklerHint(_readout, Key("Interact"), Key("UseTool"))
            : ToolReadoutText.Hint(_readout.Tool, _cut.BasketFull, Key("Interact"), Key("HeightAdjust"),
                _cut.CanRefuel);

        private void OnEndDayHold(float progress01)
        {
            SetHold(_endDayFill, progress01);
            if (_endDay != null && !_showHints)
            {
                _endDay.style.visibility = progress01 > 0f ? Visibility.Visible : Visibility.Hidden;
            }
        }

        private void OnRespawnHold(float progress01)
        {
            _respawn?.EnableInClassList("hud-respawn--shown", progress01 > 0f);
            SetHold(_respawnFill, progress01);
        }

        private static void SetHold(VisualElement fill, float progress01)
        {
            if (fill != null)
            {
                fill.style.width = Length.Percent(Mathf.Clamp01(progress01) * 100f);
            }
        }

        private void OnDayStatus(DayStatus status)
        {
            _day = status;
            _hasDay = true;
            if (!Bind() || _dayLine == null)
            {
                return;
            }
            _dayLine.text = DayIndicatorText.DayNumber(status);
            string countdown = DayIndicatorText.MatchCountdown(status);
            _matchLine.text = countdown;
            _matchLine.EnableInClassList("hud-match--today", status.IsMatchDay);
            DisplayStyle countdownDisplay = countdown.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _matchLine.style.display = countdownDisplay;
            _daySep.style.display = countdownDisplay;
            _dayBarFill.style.width = Length.Percent(Mathf.Clamp01(status.Time01) * 100f);
            _dayBarFill.EnableInClassList("hud-day-bar-fill--dusk", status.DuskWarning);
            _dayPhase.text = DayIndicatorText.Phase(status.Time01, status.DuskWarning);
            _dayPhase.EnableInClassList("hud-day-phase--dusk", status.DuskWarning);
            _daySpeed.text = DayIndicatorText.Speed(status.TimeScale, HintKey("TimeScale"));
            _endDayText.text = DayIndicatorText.EndDayHint(status.IsMatchDay, Key("EndDay"));
            // The band shows once per day, when the warning first turns on.
            if (status.DuskWarning && _duskBannerDay != status.Day)
            {
                _duskBannerDay = status.Day;
                ShowNote(DuskNote, dusk: true);
            }
            else if (!status.DuskWarning && _noteIsDusk)
            {
                HideNote();
            }
        }

        private void OnDayConditions(DayConditions conditions)
        {
            _conditions = conditions;
            _hasConditions = true;
            RefreshConditions();
        }

        private void RefreshConditions()
        {
            if (!_hasConditions || !Bind())
            {
                return;
            }
            _dayWeather.text = DayConditionsText.HudWeather(_conditions);
            _dayWeather.EnableInClassList("hud-weather--hard", _conditions.Today.IsHardWeather);
            string dayEvent = DayConditionsText.HudEvent(_conditions);
            _dayEvent.text = dayEvent;
            _dayEvent.style.display = dayEvent.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnMowerCut(MowerCutInfo info)
        {
            _cut = info;
            RefreshCut();
            if (info.FirstStress && Bind())
            {
                ShowNote(ToolReadoutText.FirstStress, dusk: false);
            }
        }

        private void RefreshCut()
        {
            if (!Bind() || _cutBox == null)
            {
                return;
            }
            _cutBox.EnableInClassList("hud-cut-box--shown", _cut.MowerSelected);
            _cutLine.text = DayIndicatorText.CutHeight(_cut.CutMm);
            // The target itself is written once, beside the measured height.
            _cutLine.EnableInClassList("hud-cut--outside", DayIndicatorText.CutOutsideWindow(_cut.CutMm, IdealMin, IdealMax));
            _basketFill.style.width = Length.Percent(DayIndicatorText.BasketPercent(_cut.BasketFill01));
            _basketText.text = DayIndicatorText.BasketText(_cut.BasketFill01, _cut.BasketFull);
            _cutBox.EnableInClassList("hud-cut-box--full", _cut.BasketFull);
            // The tank: seconds left, or the refuelling while the key is held.
            _fuelRow.style.display = _cut.HasFuel ? DisplayStyle.Flex : DisplayStyle.None;
            _fuelRow.EnableInClassList("hud-fuel-row--low", _cut.FuelLow || _cut.FuelEmpty);
            _fuelFill.style.width = Length.Percent(100f * (_cut.Refuel01 > 0f ? _cut.Refuel01 : _cut.Fuel01));
            _fuelText.text = ToolReadoutText.Fuel(_cut);
            SetOptional(_fuelNote, ToolReadoutText.FuelNote(_cut));
            _toolHint.text = ToolHint();
        }

        private static void SetOptional(Label label, string text)
        {
            label.text = text;
            label.style.display = text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnToolReadout(ToolReadout readout)
        {
            _readout = readout;
            _hasReadout = true;
            RefreshReadout();
        }

        private void OnPitchView(bool shown)
        {
            _pitchView = shown;
            if (Bind())
            {
                RefreshLegend();
            }
        }

        private void RefreshLegend()
        {
            _legend.EnableInClassList("hud-legend--shown", _pitchView && _hasReadout);
            if (!_pitchView)
            {
                return;
            }
            HeldTool tool = _readout.Tool;
            _legendLowMark.text = tool == HeldTool.Liner ? "– –" : "///";
            _legendLow.text = ToolReadoutText.LegendLow(tool);
            _legendIdealMark.EnableInClassList("hud-legend-mark--painted", tool == HeldTool.Liner);
            _legendIdeal.text = ToolReadoutText.LegendIdeal(tool);
            _legendHigh.text = ToolReadoutText.LegendHigh(tool);
            _legendHighMark.text = tool == HeldTool.Fork ? "×××" : "•••";
            _legendHighMark.EnableInClassList("hud-legend-mark--bald", tool == HeldTool.Fork);
            DisplayStyle high = tool == HeldTool.Liner ? DisplayStyle.None : DisplayStyle.Flex;
            _legendHigh.style.display = high;
            _legendHighMark.style.display = high;
        }

        private void RefreshReadout()
        {
            if (!_hasReadout || !Bind())
            {
                return;
            }
            _toolTab.text = ToolReadoutText.Tab(_readout.Tool, HintKey("ToolSlot" + ((int)_readout.Tool + 1)));
            _hoseBox.EnableInClassList("hud-tool-box--shown", _readout.Tool == HeldTool.Hose);
            _sprinklerBox.EnableInClassList("hud-tool-box--shown", _readout.Tool == HeldTool.Sprinkler);
            _sprinklerCount.text = ToolReadoutText.Sprinklers(_readout);
            _sprinklerFill.style.width = Length.Percent(_readout.HandlingPercent);
            _aimRow.style.display = _readout.Tool == HeldTool.Liner ? DisplayStyle.None : DisplayStyle.Flex;
            _aimValue.text = ToolReadoutText.Aim(_readout);
            _aimValue.EnableInClassList("hud-aim--none", _readout.Aim == AimState.None);
            string state = ToolReadoutText.State(_readout);
            _aimState.text = state;
            _aimState.style.display = state.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            // A bald spot is a lack too: the fork uses the "low" colour for both.
            bool high = _readout.Aim == AimState.High && _readout.Tool != HeldTool.Fork;
            _aimState.EnableInClassList("hud-aim-state--high", high);
            _aimState.EnableInClassList("hud-aim-state--low", _readout.Aim != AimState.Ideal && !high);
            _aimTarget.text = ToolReadoutText.Target(_readout);
            _toolNote.text = ToolReadoutText.Note(_readout);
            SetOptional(_cutAdvice, ToolReadoutText.CutAdvice(_readout));
            _cutAdvice.EnableInClassList("hud-advice--deep", _readout.CutTooDeep);
            _cutLine.EnableInClassList("hud-cut--deep", _readout.CutTooDeep);
            RefreshLegend();
            _toolHint.text = ToolHint();
            if (_readout.Tool == HeldTool.Hose)
            {
                _hoseFlow.text = ToolReadoutText.Flow(_readout);
                while (_pressureSteps.childCount < _readout.PressureSteps)
                {
                    var step = new VisualElement { pickingMode = PickingMode.Ignore };
                    step.AddToClassList("hud-step");
                    _pressureSteps.Add(step);
                }
                for (int i = 0; i < _pressureSteps.childCount; i++)
                {
                    _pressureSteps[i].EnableInClassList("hud-step--on", i < _readout.PressureStep);
                }
            }
        }

        private const string DuskNote = "Hava kararıyor — gün yakında bitecek";

        /// <summary>The taped note at the top: dusk, and the first worn turf.</summary>
        private void ShowNote(string text, bool dusk)
        {
            _noteIsDusk = dusk;
            _noteHideTime = Time.unscaledTime + _duskBannerSeconds;
            _duskBanner.text = text;
            SetNoteShown(true);
        }

        private void HideNote()
        {
            _noteIsDusk = false;
            _noteHideTime = -1f;
            SetNoteShown(false);
        }

        private void SetNoteShown(bool shown)
        {
            _duskBanner.EnableInClassList("hud-dusk-banner--shown", shown);
            _duskNote.EnableInClassList("hud-dusk-note--shown", shown);
        }

        private float IdealMin => _hasContract ? _contractInfo.IdealCutMinMm : 0f;
        private float IdealMax => _hasContract ? _contractInfo.IdealCutMaxMm : 0f;

        // One paper may follow another a frame later (contract, first morning note).
        private const float ReturnDelaySeconds = 0.1f;
        private float _runningSince = -1f;
        private bool _modalOpen;

        private void OnUiModal(bool open) => _modalOpen = open;

        /// <summary>Hidden behind an open panel (verification drivers).</summary>
        public bool HiddenByPanel => _root != null && _root.style.display == DisplayStyle.None;

        private void HideBehindPanels()
        {
            if (_timeSystem == null || !Bind())
            {
                return;
            }
            _runningSince = _timeSystem.Paused || _modalOpen ? -1f : _runningSince < 0f ? Time.unscaledTime : _runningSince;
            bool shown = _runningSince >= 0f && Time.unscaledTime - _runningSince >= ReturnDelaySeconds;
            if (shown == HiddenByPanel)
            {
                _root.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void Update()
        {
            HideBehindPanels();
            if (_change != null && _change.text.Length > 0 && Time.unscaledTime >= _changeHideTime)
            {
                _change.text = "";
            }
            if (_noteHideTime >= 0f && Time.unscaledTime >= _noteHideTime)
            {
                HideNote();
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
            _contract.text = TrText.Upper(_hasContract
                ? $"Kademe {_contractInfo.Tier} · {_contractInfo.ClubName}"
                : "Sözleşme yok");
            if (_clubMark != null)
            {
                _clubMark.text = _hasContract ? DayIndicatorText.ClubMark(_contractInfo.ClubName) : "—";
            }
        }
    }
}
