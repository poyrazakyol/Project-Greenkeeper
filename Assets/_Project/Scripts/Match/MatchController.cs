using System.Diagnostics;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Pitch;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Scene host of the match day (M.5a, TDD §7). Learns the schedule from
    /// OnContractAccepted, answers "is today a match day / how many days to
    /// the next one", and plays the match when the day-end pipeline asks:
    /// the pure MatchDamageGenerator writes CPU damage, OnMatchFinished
    /// carries the report. The visual (RT_GrassState.A) follows through the
    /// pipeline's bulk SeedFromGrid — the existing damage path.
    ///
    /// 📌 No real-time match countdown or skip scene (TDD §8/§12) — the match
    /// is "played" inside the day-end pipeline (Poyraz decision, IDEAS.md).
    /// </summary>
    public sealed class MatchController : MonoBehaviour
    {
        [SerializeField] private PitchController _pitch;
        [SerializeField] private MatchDamageProfileSO _profile;
        [SerializeField] private ContractEventChannelSO _contractAcceptedChannel;
        [SerializeField] private MatchFinishedEventChannelSO _matchFinishedChannel;

        private bool[] _pitchMask;

        public bool HasContract { get; private set; }
        public ContractInfo Contract { get; private set; }
        public bool HasPlayedMatch { get; private set; }
        public MatchDamageReport LastReport { get; private set; }
        public double LastGenerationMs { get; private set; }

        private void OnEnable()
        {
            if (_contractAcceptedChannel != null)
            {
                _contractAcceptedChannel.Subscribe(OnContractAccepted);
            }
        }

        private void OnDisable()
        {
            if (_contractAcceptedChannel != null)
            {
                _contractAcceptedChannel.Unsubscribe(OnContractAccepted);
            }
        }

        private void OnContractAccepted(ContractInfo contract)
        {
            Contract = contract;
            HasContract = contract.IsValid;
        }

        /// <summary>M.8 load: the last match report (morning card / debug HUD continuity).</summary>
        public void Restore(bool hasPlayedMatch, MatchDamageReport lastReport)
        {
            HasPlayedMatch = hasPlayedMatch;
            LastReport = lastReport;
        }

        public bool IsMatchDay(int day) => HasContract && MatchCalendar.IsMatchDay(day, Contract);

        /// <summary>0 on a match day, −1 without a contract.</summary>
        public int DaysUntilNextMatch(int day) => HasContract ? MatchCalendar.DaysUntilNextMatch(day, Contract) : -1;

        public int NextMatchDay(int day) => HasContract ? MatchCalendar.NextMatchDay(day, Contract) : -1;

        /// <summary>
        /// Day-end pipeline step 0b: the match is played on the pitch the
        /// inspector just graded. Seed = stadium seed × day (deterministic).
        /// Also used by the debug [M] key (same seed: same damage pattern).
        /// </summary>
        public MatchDamageReport PlayMatch(int day)
        {
            PitchGrid grid = _pitch.Grid;
            StadiumDefinitionSO stadium = _pitch.Stadium;
            if (_pitchMask == null)
            {
                _pitchMask = PitchInspection.BuildPitchMask(grid, stadium.pitchLengthM, stadium.pitchWidthM);
            }

            var watch = Stopwatch.StartNew();
            MatchDamageReport report = MatchDamageGenerator.Apply(
                grid, _pitchMask, _profile.ToParams(stadium),
                MatchDamageGenerator.MatchSeed((uint)stadium.initialStateSeed, day));
            watch.Stop();
            LastGenerationMs = watch.Elapsed.TotalMilliseconds;

            report.Day = day;
            LastReport = report;
            HasPlayedMatch = true;
            if (_matchFinishedChannel != null)
            {
                _matchFinishedChannel.Raise(report);
            }
            return report;
        }
    }
}
