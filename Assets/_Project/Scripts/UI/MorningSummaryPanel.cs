using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Greenkeeper.UI
{
    /// <summary>
    /// Morning summary card (TDD §8, pipeline step 5 — first real UI
    /// component): listens on OnDayEnded, shows the night report and holds
    /// game time until dismissed. OnGUI-based for M.1; visual polish is M.9.
    /// M.4: waits behind any modal screen (the report card) and ignores the
    /// key press that closed it, so one Enter does not dismiss both cards.
    /// M.5a: reports last night's match (OnMatchFinished) and the schedule —
    /// "Maç: N gün sonra", or an orange match-day warning.
    /// M.5b: match income and balance (OnEconomyChanged), and an orange
    /// promotion line when the streak earned the next tier's offer.
    /// </summary>
    public sealed class MorningSummaryPanel : MonoBehaviour
    {
        private static readonly Color AccentOrange = new Color32(232, 137, 43, 255);

        [SerializeField] private DayEndedEventChannelSO _dayEndedChannel;
        [SerializeField] private TimeSystem _timeSystem;
        [Tooltip("Modal screen open/closed (M.4 report card). Optional.")]
        [SerializeField] private BoolEventChannelSO _uiModalChannel;
        [Tooltip("M.5a: last match's damage report. Optional.")]
        [SerializeField] private MatchFinishedEventChannelSO _matchFinishedChannel;
        [Tooltip("M.5b: match income + promotion. Optional.")]
        [SerializeField] private EconomyEventChannelSO _economyChannel;

        private DayReport _report;
        private MatchDamageReport _match;
        private bool _hasMatch;
        private EconomyDelta _income;
        private bool _hasIncome;
        private bool _visible;
        private bool _modalOpen;
        private int _modalClosedFrame = -1;
        private GUIStyle _warningStyle;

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
        }

        private void OnDayEnded(DayReport report)
        {
            _report = report;
            _visible = true;
        }

        private void OnMatchFinished(MatchDamageReport report)
        {
            _match = report;
            _hasMatch = true;
        }

        private void OnEconomyChanged(EconomyDelta delta)
        {
            if (delta.Reason == EconomyChangeReason.MatchIncome)
            {
                _income = delta;
                _hasIncome = true;
            }
        }

        private void OnUiModalChanged(bool open)
        {
            _modalOpen = open;
            if (!open)
            {
                _modalClosedFrame = Time.frameCount;
            }
        }

        private void Update()
        {
            if (!_visible || _modalOpen || Time.frameCount == _modalClosedFrame)
            {
                return;
            }
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame))
            {
                _visible = false;
                if (_timeSystem != null)
                {
                    _timeSystem.Paused = false; // resume the new morning
                }
            }
        }

        private void OnGUI()
        {
            if (!_visible || _modalOpen)
            {
                return;
            }
            if (_warningStyle == null)
            {
                _warningStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
                _warningStyle.normal.textColor = AccentOrange;
            }

            bool matchLines = _report.MatchPlayed && _hasMatch && _match.Day == _report.Day;
            string matchReason = matchLines ? MatchReason(_match) : "";
            bool incomeLine = _hasIncome && _income.Day == _report.Day;
            bool promotionLine = incomeLine && _income.PromotionEarned;
            int erodedCells = _report.ErodedCellCount + _report.ErosionSpreadCellCount;
            bool erosionLine = erodedCells > 0;
            int extra = (matchLines ? 1 : 0) + (matchReason.Length > 0 ? 1 : 0) + (_report.NextMatchInDays >= 0 ? 1 : 0)
                        + (incomeLine ? 1 : 0) + (promotionLine ? 1 : 0) + (erosionLine ? 1 : 0);
            float height = 180f + extra * 26f;

            var panel = new Rect(Screen.width * 0.5f - 240f, Screen.height * 0.5f - height * 0.5f, 480f, height);
            GUI.Box(panel, GUIContent.none);
            GUI.Box(panel, GUIContent.none); // double box: stronger backdrop without a skin

            float x = panel.x + 20f;
            float y = panel.y + 16f;
            GUI.Label(new Rect(x, y, 440f, 26f), $"— Gün {_report.Day} bitti —");
            y += 36f;

            if (matchLines)
            {
                GUI.Label(new Rect(x, y, 440f, 22f),
                    $"Maç oynandı: {_match.DivotCount} divot, sahanın %{_match.BaldRatio * 100f:0.0}'i kel");
                y += 26f;
                if (matchReason.Length > 0)
                {
                    GUI.Label(new Rect(x, y, 440f, 22f), matchReason);
                    y += 26f;
                }
            }

            if (incomeLine)
            {
                GUI.Label(new Rect(x, y, 440f, 22f),
                    $"Maç geliri {Money.FormatSigned(_income.Change)} · Bakiye {Money.Format(_income.Balance)}");
                y += 26f;
            }
            if (promotionLine)
            {
                GUI.Label(new Rect(x, y, 440f, 22f),
                    $"TERFİ: {_income.NextClubName} (Kademe {_income.NextTier}) teklif gönderdi", _warningStyle);
                y += 26f;
            }

            GUI.Label(new Rect(x, y, 440f, 22f), $"Gece: çim ortalama +{_report.AverageGrowthMm:F1} mm uzadı");
            y += 26f;
            GUI.Label(new Rect(x, y, 440f, 22f),
                _report.DriedCellCount > 0 ? $"{_report.DriedCellCount} bölge kurudu" : "Kuruyan bölge yok");
            y += 26f;
            GUI.Label(new Rect(x, y, 440f, 22f), $"Nem değişimi: {_report.AverageMoistureDelta:+0.0;-0.0} (ortalama)");
            y += 26f;
            if (erosionLine)
            {
                // M.6: neglect is visible on the card — a nudge to repair, not a penalty line.
                GUI.Label(new Rect(x, y, 440f, 22f),
                    $"Onarılmayan hasar büyüdü: {erodedCells} hücre", _warningStyle);
                y += 26f;
            }

            if (_report.NextMatchInDays == 0)
            {
                GUI.Label(new Rect(x, y, 440f, 22f), "BUGÜN MAÇ GÜNÜ — akşam [K] ile maç öncesi denetim", _warningStyle);
                y += 26f;
            }
            else if (_report.NextMatchInDays > 0)
            {
                GUI.Label(new Rect(x, y, 440f, 22f),
                    _report.NextMatchInDays == 1 ? "Maç: yarın" : $"Maç: {_report.NextMatchInDays} gün sonra");
                y += 26f;
            }

            GUI.Label(new Rect(x, panel.yMax - 34f, 440f, 22f),
                $"[Enter/E] Gün {_report.Day + 1} — yeni güne başla");
        }

        /// <summary>Why the match hurt more than usual (kick-off conditions), or empty.</summary>
        private static string MatchReason(in MatchDamageReport m)
        {
            bool wet = m.WetBoostAvg >= 1.05f;
            bool longGrass = m.LongGrassBoostAvg >= 1.05f;
            if (wet && longGrass)
            {
                return "Islak zemin ve uzun çim hasarı artırdı.";
            }
            if (wet)
            {
                return "Islak zemin hasarı artırdı.";
            }
            return longGrass ? "Uzun çim hasarı artırdı." : "";
        }
    }
}
