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

        private void Update()
        {
            if (_input.TimeScale.WasPressedThisFrame())
            {
                _timeSystem.CycleTimeScale();
            }
            // Blocked while paused (morning summary open).
            if (_input.EndDay.WasPressedThisFrame() && !_timeSystem.Paused)
            {
                EndDay();
            }
        }

        /// <summary>
        /// TDD §8 deterministic pipeline, with the M.4 inspection in front:
        /// 0) inspection             (M.4 — reads the DAY-END state, publishes
        ///                            OnInspectionCompleted; the report card
        ///                            holds the morning summary until closed)
        /// 0b) match                 (M.5a — match days only: seeded damage on
        ///                            the CPU grid, OnMatchFinished)
        /// 1) pitch day-end simulation (M.6: neglect erosion, then growth)
        /// 2) economy day end        (M.5b — match income + promotion streak)
        /// 3) autosave               (M.8 — hook position, nothing yet)
        /// 4) day rollover + OnDayEnded publish
        /// 5) morning summary UI     (listens on the channel)
        /// </summary>
        public void EndDay()
        {
            int endedDay = _timeSystem.CurrentDay;
            bool matchDay = _match != null && _match.IsMatchDay(endedDay);
            int daysToMatch = _match != null ? _match.DaysUntilNextMatch(endedDay) : -1;

            // 0) Inspection — BEFORE the night simulation (📌 TDD §8 lists no
            // inspection step). The inspector grades what the player prepared
            // today (TDD §6.1: inspection precedes the match on the same day);
            // after step 1 it would see tomorrow's pitch instead: grass ~1 mm
            // longer, moisture pulled to the overnight target, paint faded.
            // An in-progress stroke is closed first so it is scored as drawn
            // and does not resume across the modal card.
            if (_inspection != null && _tools != null)
            {
                _tools.ReleaseActiveUse();
                _inspection.RunInspection(endedDay, _tools.Liner.Strokes, matchDay, daysToMatch);
            }

            // 0b) Match (📌 TDD §8 lists no match step). Played AFTER the
            // pre-match inspection (the inspector sees the prepared pitch) and
            // BEFORE the night (kick-off conditions = today's moisture and
            // height). Damage lands on the CPU grid; step 4's bulk re-seed
            // carries it to RT_GrassState.A (blade cull + mud tint).
            if (matchDay)
            {
                _match.PlayMatch(endedDay);
            }

            // 1) Pitch simulation — seed ties to the stadium seed and the day,
            // so the same save state always produces the same night (TDD §3.4).
            uint daySeed = CombineSeed((uint)_pitch.Stadium.initialStateSeed, (uint)endedDay);
            // The owned liner's paint durability scales the fade (M.5b Pro liner;
            // 📌 pitch-wide, not per stroke). Visual fade below uses the same rate.
            float paintFade = PaintFadePerDay();
            // 1a) Neglect erosion (M.6) first: unrepaired damage costs health
            // and grows/spreads a little; the lost health slows tonight's
            // growth. 📌 TDD §3.4 lists erosion inside the night simulation;
            // it is a separate pure pass (it needs the grid neighbourhood).
            ErosionReport erosion = PitchNeglectErosion.Apply(_pitch.Grid.Cells, _pitch.Grid.Width,
                _pitch.Grid.Height, _growthProfile.ToErosionParams(), daySeed ^ ErosionSeedSalt);

            // 1b) Growth (boosted on re-laid turf), moisture, paint fade.
            DayEndParams simParams = _growthProfile.ToParams();
            simParams.PaintFadePerDay = paintFade;
            DayReport report = PitchDayEndSimulation.Run(_pitch.Grid.Cells, simParams, daySeed);
            report.Day = endedDay;
            report.ErodedCellCount = erosion.ErodedCellCount;
            report.ErosionSpreadCellCount = erosion.SpreadCellCount;
            report.MatchPlayed = matchDay;
            report.NextMatchInDays = _match != null ? _match.DaysUntilNextMatch(endedDay + 1) : -1;

            // 2) Economy day end (M.5b): match income (base fee × grade
            // multiplier) and the promotion streak. No daily costs. The open
            // report card fills its income row from OnEconomyChanged.
            if (_economy != null)
            {
                _economy.SettleDay(endedDay);
            }

            // 3) (M.8) autosave runs here.

            // 4) Roll over and publish. The visual layer re-seeds from the CPU
            // grid in bulk (TDD §3.4); the pattern RT is untouched on purpose —
            // stripes survive light growth like a real lawn.
            _timeSystem.AdvanceToNextMorning();
            _timeSystem.Paused = true; // 5) the summary panel unpauses on dismiss
            _bridge.SeedFromGrid(_pitch.Grid);
            // Visual paint fade mirrors the CPU PaintCoverage fade rate
            // (PitchDayEndSimulation) so painted lines dim overnight at the
            // same pace the inspector's logical value drops.
            _bridge.FadePaint(paintFade / 100f);
            _dayEndedChannel.Raise(report);
        }

        /// <summary>Keeps the erosion jitter stream independent of the growth jitter.</summary>
        private const uint ErosionSeedSalt = 0x7F4A7C15u;

        private float PaintFadePerDay()
        {
            float multiplier = _tools != null ? _tools.Liner.LinerDefinition.paintFadeMultiplier : 1f;
            return _growthProfile.paintFadePerDay * Mathf.Clamp01(multiplier);
        }

        private static uint CombineSeed(uint globalSeed, uint day)
        {
            uint n = globalSeed * 2654435761u ^ (day * 2246822519u + 374761393u);
            n ^= n >> 15;
            return n == 0 ? 1u : n;
        }
    }
}
