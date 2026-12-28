using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Pitch;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Day-end pipeline orchestrator (TDD §8). Lives in Gameplay because the
    /// pipeline ORDER must be deterministic and explicit in one place — event
    /// subscription order would be fragile — and only this assembly sees both
    /// Core (time) and Pitch (simulation). Also routes the time-scale key.
    /// </summary>
    public sealed class DayEndController : MonoBehaviour
    {
        [SerializeField] private TimeSystem _timeSystem;
        [SerializeField] private PitchController _pitch;
        [SerializeField] private PitchRenderBridge _bridge;
        [SerializeField] private GrassGrowthProfileSO _growthProfile;
        [SerializeField] private DayEndedEventChannelSO _dayEndedChannel;
        [SerializeField] private PlayerInputProvider _input;
        [Tooltip("Pipeline step 0 (M.4): grades the pitch before the night runs.")]
        [SerializeField] private InspectionController _inspection;
        [Tooltip("Source of the liner's recorded strokes for the line item.")]
        [SerializeField] private ToolController _tools;
        [Tooltip("Pipeline step 0b (M.5a): plays the match on match days.")]
        [SerializeField] private MatchController _match;
        [Tooltip("Pipeline step 2 (M.5b): match income + promotion.")]
        [SerializeField] private EconomyController _economy;
        [Tooltip("M.10d: day plans (evening training, next morning's weather and event).")]
        [SerializeField] private DayPlanController _dayPlans;
        [Tooltip("M.10d: takes the season card's pictures at the match inspection.")]
        [SerializeField] private SeasonController _season;
        [Tooltip("Pipeline step 3 (M.8): day-end autosave.")]
        [SerializeField] private SaveController _save;
        [Tooltip("M.8.5a: day status for the player HUD day indicator (day, time of day, match countdown, dusk warning).")]
        [SerializeField] private DayStatusEventChannelSO _dayStatusChannel;
        [Tooltip("M.8.5a: game seconds before the day ends at which the dusk warning starts (60 = one real minute at 1x).")]
        [SerializeField] private float _duskWarningGameSeconds = 60f;
        [Tooltip("M.8.5a: day status publish interval (real seconds).")]
        [SerializeField] private float _statusIntervalSeconds = 0.25f;

        [Tooltip("M.10b: seconds [K] must be held to end the day.")]
        [SerializeField] private float _endDayHoldSeconds = 1f;
        [Tooltip("M.10b: progress of the running [K] hold, 0-1 (player HUD bar).")]
        [SerializeField] private FloatEventChannelSO _endDayHoldChannel;

        private HoldTimer _endDayHold;
        private float _lastHold;
        private float _nextStatusTime;
        private DayStatus _lastStatus;
        private bool _hasStatus;

        /// <summary>Latest published day status (verification drivers, tests).</summary>
        public DayStatus LastStatus => _lastStatus;

        private void Update()
        {
            if (_input.TimeScale.WasPressedThisFrame())
            {
                _timeSystem.CycleTimeScale();
            }
            // Blocked while paused (morning summary open).
            // M.10b: held, not tapped — it runs the inspection and the match.
            if (_endDayHold.Tick(_input.EndDay.WasPressedThisFrame(), _input.EndDay.IsPressed(),
                _timeSystem.Paused || _input.ModalOpen, Time.unscaledDeltaTime, _endDayHoldSeconds))
            {
                EndDay();
            }
            // M.8.5a: the day ends on its own when the evening runs out — the
            // same pipeline as [K]. Game time stands still while any modal is
            // open (Paused), so this never fires over the shop or pause menu.
            else if (_timeSystem.DayOver && !_timeSystem.Paused)
            {
                EndDay();
            }
            PublishStatus();
            PublishHold();
        }

        private void PublishHold()
        {
            float hold = _endDayHold.Progress01;
            if (hold == _lastHold)
            {
                return;
            }
            _lastHold = hold;
            if (_endDayHoldChannel != null)
            {
                _endDayHoldChannel.Raise(hold);
            }
        }

        /// <summary>
        /// Day status for the HUD (M.8.5a): throttled, plus immediately when a
        /// field the indicator shows as a state (day, countdown, dusk) flips.
        /// </summary>
        private void PublishStatus()
        {
            int day = _timeSystem.CurrentDay;
            var status = new DayStatus
            {
                Day = day,
                Time01 = _timeSystem.DayTime01,
                DaysUntilMatch = _match != null ? _match.DaysUntilNextMatch(day) : -1,
                IsMatchDay = _match != null && _match.IsMatchDay(day),
                DuskWarning = IsDusk(_timeSystem.RemainingGameSeconds, _timeSystem.DayLengthSeconds, _duskWarningGameSeconds),
                TimeScale = _timeSystem.TimeScale
            };
            bool flipped = !_hasStatus || status.Day != _lastStatus.Day || status.DuskWarning != _lastStatus.DuskWarning
                || status.DaysUntilMatch != _lastStatus.DaysUntilMatch || status.TimeScale != _lastStatus.TimeScale;
            if (!flipped && Time.unscaledTime < _nextStatusTime)
            {
                return;
            }
            _nextStatusTime = Time.unscaledTime + _statusIntervalSeconds;
            _lastStatus = status;
            _hasStatus = true;
            if (_dayStatusChannel != null)
            {
                _dayStatusChannel.Raise(status);
            }
        }

        /// <summary>
        /// Pure dusk rule (M.8.5a): the warning is on while the day has at most
        /// <paramref name="warningGameSeconds"/> left. Game seconds, not real:
        /// at 4x/12x the whole day is shorter in real time, and so is the warning.
        /// </summary>
        public static bool IsDusk(float remainingGameSeconds, float dayLengthSeconds, float warningGameSeconds)
        {
            return dayLengthSeconds > 0f && warningGameSeconds > 0f && remainingGameSeconds <= warningGameSeconds;
        }

        /// <summary>
        /// TDD §8 deterministic pipeline, with the M.4 inspection in front:
        /// -) rest of the day        (M.10d — drying and rain of the hours that
        ///                            are left; ending early is no way around
        ///                            the weather. Sprinklers do not run in them)
        /// 0) inspection             (M.4 — reads the DAY-END state, publishes
        ///                            OnInspectionCompleted; the report card
        ///                            holds the morning summary until closed)
        /// 0b) match                 (M.5a — match days only: seeded damage on
        ///                            the CPU grid, OnMatchFinished)
        /// 0c) youth training        (M.10d — wears its zone, never on a match day)
        /// 1) night simulation       (M.6: neglect erosion, then growth —
        ///                            pure core in NightPipeline)
        /// 2) economy day end        (M.5b — match income + promotion streak)
        /// -) day rollover, next day's plan (M.10d: weather, mole heaps) +
        ///    visual refresh (SeedFromGrid, paint fade)
        /// 3) autosave               (M.8 — 📌 after the rollover: the slot
        ///                            holds the next morning)
        /// 4) OnDayEnded publish
        /// 5) morning summary UI     (listens on the channel)
        /// </summary>
        public void EndDay()
        {
            int endedDay = _timeSystem.CurrentDay;
            bool matchDay = _match != null && _match.IsMatchDay(endedDay);
            int daysToMatch = _match != null ? _match.DaysUntilNextMatch(endedDay) : -1;

            if (_tools != null)
            {
                _tools.ReleaseActiveUse();
            }
            _pitch.FinishMoistureDay();
            _bridge.SyncMoistureNow(_pitch.Grid); // the match photo shows the evening too

            // 0) Inspection — BEFORE the night simulation (📌 TDD §8 lists no
            // inspection step). The inspector grades what the player prepared
            // today (TDD §6.1: inspection precedes the match on the same day);
            // after step 1 it would see tomorrow's pitch instead: grass ~1 mm
            // longer, moisture pulled to the overnight target, paint faded.
            // An in-progress stroke is closed first so it is scored as drawn
            // and does not resume across the modal card.
            if (_inspection != null && _tools != null)
            {
                InspectionReport inspected = _inspection.RunInspection(endedDay, _tools.Liner.Strokes, matchDay, daysToMatch);
                if (matchDay && _season != null)
                {
                    _season.TakeMatchPhoto(endedDay, inspected.Tier);
                }
            }

            // 0b) Match (📌 TDD §8 lists no match step). Played AFTER the
            // pre-match inspection (the inspector sees the prepared pitch) and
            // BEFORE the night (kick-off conditions = today's moisture and
            // height). Damage lands on the CPU grid; the rollover bulk re-seed
            // carries it to RT_GrassState.A (blade cull + mud tint).
            if (matchDay)
            {
                _match.PlayMatch(endedDay);
            }

            // 0c) The day's small event, if it is a training.
            if (_dayPlans != null)
            {
                _dayPlans.RunEvening(matchDay);
            }

            // 1) Night simulation (pure core shared with the save determinism
            // test): seed ties to the stadium seed and the day, so the same
            // save state always produces the same night (TDD §3.4).
            // 1a) Neglect erosion (M.6) first: unrepaired damage costs health
            // and grows/spreads a little; the lost health slows tonight's
            // growth. 📌 TDD §3.4 lists erosion inside the night simulation;
            // it is a separate pure pass (it needs the grid neighbourhood).
            // 1b) Growth (boosted on re-laid turf), moisture, paint fade.
            // The owned liner's paint durability scales the fade (M.5b Pro liner;
            // 📌 pitch-wide, not per stroke). Visual fade below uses the same rate.
            float paintFade = PaintFadePerDay();
            DayEndParams simParams = _growthProfile.ToParams();
            simParams.PaintFadePerDay = paintFade;
            DayReport report = NightPipeline.Run(_pitch.Grid.Cells, _pitch.Grid.Width, _pitch.Grid.Height,
                _growthProfile.ToErosionParams(), simParams, (uint)_pitch.Stadium.initialStateSeed, endedDay);
            report.MatchPlayed = matchDay;
            report.NextMatchInDays = _match != null ? _match.DaysUntilNextMatch(endedDay + 1) : -1;

            // 2) Economy day end (M.5b): match income (base fee × grade
            // multiplier) and the promotion streak. No daily costs. The open
            // report card fills its income row from OnEconomyChanged.
            if (_economy != null)
            {
                _economy.SettleDay(endedDay);
            }

            // Roll over. The visual layer re-seeds from the CPU grid in bulk
            // (TDD §3.4); the pattern RT is untouched on purpose — stripes
            // survive light growth like a real lawn.
            _timeSystem.AdvanceToNextMorning();
            _timeSystem.Paused = true; // 5) the summary panel unpauses on dismiss
            if (_dayPlans != null)
            {
                _dayPlans.BeginDay(); // before the re-seed: heaps damage the grid
            }
            _bridge.SeedFromGrid(_pitch.Grid);
            // Visual paint fade mirrors the CPU PaintCoverage fade rate
            // (PitchDayEndSimulation) so painted lines dim overnight at the
            // same pace the inspector's logical value drops.
            _bridge.FadePaint(paintFade / 100f);

            // 3) Autosave (M.8). 📌 TDD §8 places it before the rollover;
            // here it runs AFTER rollover + visual refresh so the slot holds
            // the next morning exactly as the player will see it (the grass
            // detail RT is then a pure function of the grid and is not
            // stored). Called directly — ordering, not a subscription.
            if (_save != null)
            {
                _save.SaveNow(SaveReason.DayEnd);
            }

            // 4) Publish; 5) the morning summary listens on the channel.
            _dayEndedChannel.Raise(report);
        }

        private float PaintFadePerDay()
        {
            float multiplier = _tools != null ? _tools.Liner.LinerDefinition.paintFadeMultiplier : 1f;
            return _growthProfile.paintFadePerDay * Mathf.Clamp01(multiplier);
        }
    }
}
