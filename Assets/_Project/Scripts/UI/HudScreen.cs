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
    /// M.9-UI: world-layer blocks (Docs/ui-ref/hud.png) — club monogram and
    /// day / match countdown top left with a day bar and a time-of-day phase
    /// (no clock), the selected tool's block bottom left (cut height, ideal
    /// window, basket fill), money bottom right; the dusk warning is a taped
    /// note. Verification texts keep their M.8.5a wording (DayLine, CutLine).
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
        [Tooltip("M.8.5a: mower cut height while the mower is selected.")]
        [SerializeField] private MowerCutEventChannelSO _mowerCutChannel;
        [Tooltip("M.10b: progress of the [K] end-day hold.")]
        [SerializeField] private FloatEventChannelSO _endDayHoldChannel;
        [Tooltip("M.10b: progress of the [R] back-to-start hold.")]
        [SerializeField] private FloatEventChannelSO _respawnHoldChannel;
        [Tooltip("Seconds the dusk warning band stays visible.")]
        [SerializeField] private float _duskBannerSeconds = 6f;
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
        private Label _dayLine;
        private Label _matchLine;
        private VisualElement _daySep;
        private Label _dayPhase;
        private Label _daySpeed;
        private Label _endDayText;
        private VisualElement _endDayFill;
        private VisualElement _respawnFill;
        private Label _clubMark;
        private Label _cutIdeal;
        private VisualElement _basketFill;
        private Label _basketText;
        private VisualElement _dayBarFill;
        private Label _duskBanner;
        private VisualElement _duskNote;
        private float _duskBannerHideTime = -1f;
        private int _duskBannerDay = -1;
        private VisualElement _cutBox;
        private Label _cutLine;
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
        public string RepairText => _repairProgress != null ? _repairProgress.text : "";
        public bool RepairShown => _repairBox != null && _repairBox.ClassListContains("hud-repair-box--shown");
        public bool RepairDoneShown => _repairDone != null && _repairDone.ClassListContains("hud-repair-done--shown");
        public string DayText => _dayLine != null && _hasDay ? DayIndicatorText.DayLine(_day) : "";
        public string PhaseText => _dayPhase != null ? _dayPhase.text : "";
        public string BasketText => _basketText != null ? _basketText.text : "";
        public bool DayBarDusk => _dayBarFill != null && _dayBarFill.ClassListContains("hud-day-bar-fill--dusk");
        public bool DuskBannerShown => _duskBanner != null && _duskBanner.ClassListContains("hud-dusk-banner--shown");
        public string CutText => _cutLine != null
            ? DayIndicatorText.CutLine(_cut.CutMm, IdealMin, IdealMax)
            : "";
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
            if (_mowerCutChannel != null)
            {
                _mowerCutChannel.Subscribe(OnMowerCut);
            }
            if (_endDayHoldChannel != null)
            {
                _endDayHoldChannel.Subscribe(OnEndDayHold);
            }
            if (_respawnHoldChannel != null)
            {
                _respawnHoldChannel.Subscribe(OnRespawnHold);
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
            if (_mowerCutChannel != null)
            {
                _mowerCutChannel.Unsubscribe(OnMowerCut);
            }
            if (_endDayHoldChannel != null)
            {
                _endDayHoldChannel.Unsubscribe(OnEndDayHold);
            }
            if (_respawnHoldChannel != null)
            {
                _respawnHoldChannel.Unsubscribe(OnRespawnHold);
            }
            _balance = null;
        }

        private void Start()
        {
            Bind();
            Refresh();
            RefreshCut();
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
            _balance = root.Q<Label>("balance");
            _change = root.Q<Label>("change");
            _contract = root.Q<Label>("contract");
            _repairBox = root.Q<VisualElement>("repair-box");
            _repairProgress = root.Q<Label>("repair-progress");
            _repairDone = root.Q<Label>("repair-done");
            _dayLine = root.Q<Label>("day-line");
            _matchLine = root.Q<Label>("match-line");
            _daySep = root.Q<VisualElement>("day-sep");
            _dayPhase = root.Q<Label>("day-phase");
            _daySpeed = root.Q<Label>("day-speed");
            _endDayText = root.Q<Label>("end-day-text");
            _endDayFill = root.Q<VisualElement>("end-day-fill");
            _respawnFill = root.Q<VisualElement>("respawn-fill");
            _clubMark = root.Q<Label>("club-mark");
            _cutIdeal = root.Q<Label>("cut-ideal");
            _basketFill = root.Q<VisualElement>("basket-fill");
            _basketText = root.Q<Label>("basket-text");
            _dayBarFill = root.Q<VisualElement>("day-bar-fill");
            _duskBanner = root.Q<Label>("dusk-banner");
            _duskNote = root.Q<VisualElement>("dusk-note");
            _cutBox = root.Q<VisualElement>("cut-box");
            _cutLine = root.Q<Label>("cut-line");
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
            _repairProgress.text = $"ONARIM %{percent} · KALAN KEL NOKTA {progress.BaldSpots}";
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

        private void OnEndDayHold(float progress01) => SetHold(_endDayFill, progress01);

        private void OnRespawnHold(float progress01) => SetHold(_respawnFill, progress01);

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
            _daySpeed.text = DayIndicatorText.Speed(status.TimeScale);
            _endDayText.text = DayIndicatorText.EndDayHint(status.IsMatchDay);
            // The band shows once per day, when the warning first turns on.
            if (status.DuskWarning && _duskBannerDay != status.Day)
            {
                _duskBannerDay = status.Day;
                SetDuskShown(true);
                _duskBannerHideTime = Time.unscaledTime + _duskBannerSeconds;
            }
            else if (!status.DuskWarning && _duskBannerHideTime >= 0f)
            {
                _duskBannerHideTime = -1f;
                SetDuskShown(false);
            }
        }

        private void OnMowerCut(MowerCutInfo info)
        {
            _cut = info;
            RefreshCut();
        }

        private void RefreshCut()
        {
            if (!Bind() || _cutBox == null)
            {
                return;
            }
            _cutBox.EnableInClassList("hud-cut-box--shown", _cut.MowerSelected);
            float min = IdealMin;
            float max = IdealMax;
            _cutLine.text = DayIndicatorText.CutHeight(_cut.CutMm);
            _cutIdeal.text = DayIndicatorText.IdealWindow(min, max);
            _cutIdeal.EnableInClassList("hud-cut--outside", DayIndicatorText.CutOutsideWindow(_cut.CutMm, min, max));
            _basketFill.style.width = Length.Percent(DayIndicatorText.BasketPercent(_cut.BasketFill01));
            _basketText.text = DayIndicatorText.BasketText(_cut.BasketFill01, _cut.BasketFull);
            _cutBox.EnableInClassList("hud-cut-box--full", _cut.BasketFull);
        }

        private void SetDuskShown(bool shown)
        {
            _duskBanner?.EnableInClassList("hud-dusk-banner--shown", shown);
            _duskNote?.EnableInClassList("hud-dusk-note--shown", shown);
        }

        private float IdealMin => _hasContract ? _contractInfo.IdealCutMinMm : 0f;
        private float IdealMax => _hasContract ? _contractInfo.IdealCutMaxMm : 0f;

        private void Update()
        {
            if (_change != null && _change.text.Length > 0 && Time.unscaledTime >= _changeHideTime)
            {
                _change.text = "";
            }
            if (_duskBannerHideTime >= 0f && Time.unscaledTime >= _duskBannerHideTime)
            {
                _duskBannerHideTime = -1f;
                SetDuskShown(false);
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
