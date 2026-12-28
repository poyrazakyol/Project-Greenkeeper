using System.Collections.Generic;
using System.Diagnostics;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Pitch;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Scene host of the inspection (M.4, TDD §6). Holds the league standard
    /// and item definitions, runs the pure PitchInspection on the CPU grid and
    /// publishes the report on OnInspectionCompleted. Invoked by the day-end
    /// pipeline as step 0 — BEFORE the night simulation — so the inspector
    /// grades the pitch the player prepared today (see DayEndController).
    ///
    /// 📌 No inspector NPC / tour (TDD §6.1): the measurement is instant,
    /// tied to "End Day" instead of a match-day "Start Inspection".
    /// </summary>
    public sealed class InspectionController : MonoBehaviour
    {
        [SerializeField] private PitchController _pitch;
        [SerializeField] private LineLayoutSO _lineLayout;
        [Tooltip("Available league standards; M.7 contracts will choose. Debug [O] cycles.")]
        [SerializeField] private LeagueStandardSO[] _leagues;
        [SerializeField] private int _activeLeagueIndex;
        [Tooltip("One definition per InspectionItemKind (order does not matter).")]
        [SerializeField] private InspectionItemSO[] _items;
        [SerializeField] private GradeEventChannelSO _reportChannel;
        [Tooltip("M.5a: the accepted contract picks the league standard by tier.")]
        [SerializeField] private ContractEventChannelSO _contractAcceptedChannel;
        [Tooltip("M.10d: a derby raises every grade threshold for the day.")]
        [SerializeField] private DayConditionsEventChannelSO _dayConditionsChannel;

        private float _gradeOffset;
        private bool[] _pitchMask;
        private string _clubName = "";
        private IdealLine[] _ideal;
        private LineCoverageTracker _lineTracker;
        private readonly List<Vector2> _coveredBuffer = new List<Vector2>(4096);

        public LeagueStandardSO ActiveLeague =>
            _leagues != null && _leagues.Length > 0
                ? _leagues[Mathf.Clamp(_activeLeagueIndex, 0, _leagues.Length - 1)]
                : null;

        /// <summary>The active league's standard with today's extra strictness; the card and the HUD both use it.</summary>
        public InspectionStandard ActiveStandard => ActiveLeague.ToStandard().WithGradeOffset(_gradeOffset);

        public double LastEvaluationMs { get; private set; }
        public InspectionScores LastScores { get; private set; }
        public bool HasReport { get; private set; }
        public InspectionReport LastReport { get; private set; }

        private void OnEnable()
        {
            if (_contractAcceptedChannel != null)
            {
                _contractAcceptedChannel.Subscribe(OnContractAccepted);
            }
            if (_dayConditionsChannel != null)
            {
                _dayConditionsChannel.Subscribe(OnDayConditions);
            }
        }

        private void OnDisable()
        {
            if (_contractAcceptedChannel != null)
            {
                _contractAcceptedChannel.Unsubscribe(OnContractAccepted);
            }
            if (_dayConditionsChannel != null)
            {
                _dayConditionsChannel.Unsubscribe(OnDayConditions);
            }
        }

        private void OnDayConditions(DayConditions conditions) => _gradeOffset = conditions.GradeOffset;

        private void OnContractAccepted(ContractInfo contract)
        {
            _clubName = contract.ClubName ?? "";
            if (_leagues == null)
            {
                return;
            }
            for (int i = 0; i < _leagues.Length; i++)
            {
                if (_leagues[i] != null && _leagues[i].tier == contract.Tier)
                {
                    _activeLeagueIndex = i;
                    return;
                }
            }
            UnityEngine.Debug.LogWarning($"[Inspection] No league standard for contract tier {contract.Tier}; keeping {ActiveLeague?.leagueName}.");
        }

        public void CycleLeague()
        {
            if (_leagues != null && _leagues.Length > 0)
            {
                _activeLeagueIndex = (_activeLeagueIndex + 1) % _leagues.Length;
            }
        }

        /// <summary>Scores the current grid without publishing (debug preview).</summary>
        public InspectionScores Evaluate(IReadOnlyList<LineStroke> strokes)
        {
            EnsureCaches();
            InspectionStandard standard = ActiveStandard;
            var watch = Stopwatch.StartNew();
            InspectionScores scores = PitchInspection.Evaluate(
                _pitch.Grid, _pitchMask, strokes, _ideal, _lineLayout.ToScoreParams(), standard, _coveredBuffer);
            watch.Stop();
            LastEvaluationMs = watch.Elapsed.TotalMilliseconds;
            LastScores = scores;
            return scores;
        }

        /// <summary>
        /// Day-end pipeline step 0: score, build the card, publish. M.5a: the
        /// card runs every day — on a match day it is the pre-match inspection,
        /// otherwise a daily review carrying the days left to the next match.
        /// </summary>
        public InspectionReport RunInspection(int day, IReadOnlyList<LineStroke> strokes,
            bool isMatchDay = false, int daysUntilNextMatch = -1)
        {
            InspectionScores scores = Evaluate(strokes);
            LeagueStandardSO league = ActiveLeague;
            InspectionReport report = InspectionFeedback.BuildReport(
                scores, ActiveStandard, day, league.leagueName, league.tier,
                DisplayNames(), Pools());
            report.IsMatchDay = isMatchDay;
            report.DaysUntilNextMatch = daysUntilNextMatch;
            report.ClubName = _clubName;
            report.GradeOffset = _gradeOffset;
            LastReport = report;
            HasReport = true;
            if (_reportChannel != null)
            {
                _reportChannel.Raise(report);
            }
            return report;
        }

        /// <summary>
        /// One card item for the player HUD (M.10b), measured like the card
        /// does but only for that item; publishes nothing.
        /// </summary>
        public AreaMeasure MeasureItem(InspectionItemKind kind, IReadOnlyList<LineStroke> strokes)
        {
            EnsureCaches();
            InspectionStandard standard = ActiveStandard;
            switch (kind)
            {
                case InspectionItemKind.GrassHeight:
                    return ToolReadoutRules.Height(_pitch.Grid.Cells, _pitchMask, standard);
                case InspectionItemKind.Moisture:
                    return ToolReadoutRules.Moisture(_pitch.Grid.Cells, _pitchMask, standard);
                case InspectionItemKind.Damage:
                    return ToolReadoutRules.Damage(_pitch.Grid.Cells, _pitchMask, standard);
                default:
                    _lineTracker = _lineTracker ?? new LineCoverageTracker(_ideal, _lineLayout.ToScoreParams());
                    return ToolReadoutRules.Lines(_pitch.Grid, _lineTracker, strokes, standard);
            }
        }

        private void EnsureCaches()
        {
            if (_pitchMask == null)
            {
                StadiumDefinitionSO stadium = _pitch.Stadium;
                _pitchMask = PitchInspection.BuildPitchMask(_pitch.Grid, stadium.pitchLengthM, stadium.pitchWidthM);
            }
            if (_ideal == null)
            {
                _ideal = _lineLayout.BuildIdeal();
            }
        }

        private InspectionItemSO ItemFor(InspectionItemKind kind)
        {
            if (_items == null)
            {
                return null;
            }
            for (int i = 0; i < _items.Length; i++)
            {
                if (_items[i] != null && _items[i].kind == kind)
                {
                    return _items[i];
                }
            }
            return null;
        }

        private string[] DisplayNames()
        {
            var names = new string[PitchInspection.ItemCount];
            for (int k = 0; k < names.Length; k++)
            {
                InspectionItemSO item = ItemFor((InspectionItemKind)k);
                names[k] = item != null ? item.displayName : ((InspectionItemKind)k).ToString();
            }
            return names;
        }

        private string[][][] Pools()
        {
            var pools = new string[PitchInspection.ItemCount][][];
            for (int k = 0; k < pools.Length; k++)
            {
                InspectionItemSO item = ItemFor((InspectionItemKind)k);
                pools[k] = item != null ? item.Pools : null;
            }
            return pools;
        }
    }
}
