using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Season host (M.8.5b). Keeps the first season's log (SeasonLedger): the
    /// economy's match settlement (same Economy subsystem — direct call)
    /// records each match; the final contract's <c>seasonEndMatches</c>-th
    /// match ends the season. The season card is announced on
    /// OnSeasonCompleted once time runs again (after the report card, shop
    /// and morning summary — the promotion offer's pattern) and stays pending
    /// (saved) until the screen reports it closed on OnSeasonScreenClosed.
    /// Play then goes on with the same contract; the card is shown once.
    /// </summary>
    public sealed class SeasonController : MonoBehaviour
    {
        [SerializeField] private TimeSystem _timeSystem;
        [SerializeField] private ContractController _contracts;
        [SerializeField] private SeasonCompletedEventChannelSO _completedChannel;
        [Tooltip("Raised by the season screen when it closes (payload: leaving to the main menu).")]
        [SerializeField] private BoolEventChannelSO _screenClosedChannel;

        [Tooltip("M.10d: pictures of the first and the last match. Optional.")]
        [SerializeField] private PitchPhotographer _photographer;

        private readonly SeasonLedger _ledger = new SeasonLedger();
        private bool _announced;

        public SeasonLedger Ledger => _ledger;
        public SeasonPhoto FirstPhoto { get; private set; }
        public SeasonPhoto LastPhoto { get; private set; }

        /// <summary>Match inspection (day-end pipeline): the pitch as the inspector sees it, until the season is over.</summary>
        public void TakeMatchPhoto(int day, int tier)
        {
            if (_photographer == null || _ledger.Completed)
            {
                return;
            }
            var photo = new SeasonPhoto { Day = day, Tier = tier, Jpg = _photographer.Shoot() };
            if (photo.IsEmpty)
            {
                return;
            }
            if (FirstPhoto.IsEmpty)
            {
                FirstPhoto = photo;
            }
            LastPhoto = photo;
        }

        /// <summary>M.8 load.</summary>
        public void RestorePhotos(SeasonPhoto first, SeasonPhoto last)
        {
            FirstPhoto = first;
            LastPhoto = last;
        }

        private void OnEnable()
        {
            if (_screenClosedChannel != null)
            {
                _screenClosedChannel.Subscribe(OnScreenClosed);
            }
        }

        private void OnDisable()
        {
            if (_screenClosedChannel != null)
            {
                _screenClosedChannel.Unsubscribe(OnScreenClosed);
            }
        }

        private void Update()
        {
            // Time runs = no report card, shop, summary, pause menu or offer open.
            if (!_ledger.ScreenPending || _announced || _timeSystem == null || _timeSystem.Paused ||
                _contracts == null || !_contracts.HasContract || _contracts.HasQueuedOffer)
            {
                return;
            }
            _announced = true;
            if (_completedChannel != null)
            {
                _completedChannel.Raise(BuildSummary());
            }
        }

        /// <summary>Economy settlement of a played match (day-end pipeline step 2).</summary>
        public void RecordMatch(int day, in InspectionReport report, int income, bool promotionEarned)
        {
            if (_ledger.Completed)
            {
                return;
            }
            _ledger.RecordMatch(new SeasonMatchEntry
            {
                Day = day,
                Tier = report.Tier,
                Score = report.TotalScore,
                Grade = report.Grade,
                Income = income,
                Derby = report.GradeOffset > 0f
            });
            if (promotionEarned)
            {
                _ledger.RecordPromotion(day);
            }
            TryComplete(day);
        }

        private void TryComplete(int endedDay)
        {
            ContractSO contract = _contracts != null ? _contracts.ActiveContract : null;
            if (contract == null)
            {
                return;
            }
            int played = MatchCalendar.MatchesPlayedThrough(endedDay, _contracts.Active);
            if (SeasonRule.IsComplete(contract.nextContract == null, contract.seasonEndMatches, played) &&
                _ledger.Complete(endedDay))
            {
                Debug.Log($"[Season] Season complete on day {endedDay}: {_ledger.Matches.Count} matches, " +
                          $"average {_ledger.AverageScore:F1}.");
            }
        }

        private void OnScreenClosed(bool toMainMenu)
        {
            _ledger.MarkScreenShown();
            _announced = false;
        }

        public SeasonSummary BuildSummary()
        {
            ContractSO contract = _contracts != null ? _contracts.ActiveContract : null;
            float average = _ledger.AverageScore;
            InspectionGrade seasonGrade = contract != null && contract.league != null
                ? PitchInspection.GradeFor(average, contract.league.ToStandard())
                : InspectionGrade.F;
            var matches = new SeasonMatchEntry[_ledger.Matches.Count];
            for (int i = 0; i < matches.Length; i++)
            {
                matches[i] = _ledger.Matches[i];
            }
            return new SeasonSummary
            {
                ClubName = contract != null ? contract.clubName : "",
                LeagueName = contract != null && contract.league != null ? contract.league.leagueName : "",
                Tier = contract != null ? contract.Tier : 0,
                LastDay = _ledger.CompletedDay,
                PromotionDay = _ledger.PromotionDay,
                Matches = matches,
                AverageScore = average,
                SeasonGrade = matches.Length > 0 ? seasonGrade : InspectionGrade.F,
                BestGrade = _ledger.BestGrade,
                TotalIncome = _ledger.TotalIncome,
                PartialLog = _ledger.PartialLog,
                FirstPhoto = FirstPhoto,
                LastPhoto = LastPhoto
            };
        }

        /// <summary>M.8 load (contract already restored): the saved log.</summary>
        public void Restore(System.Collections.Generic.IEnumerable<SeasonMatchEntry> matches, int promotionDay,
            bool completed, int completedDay, bool screenPending, bool partialLog)
        {
            _ledger.Restore(matches, promotionDay, completed, completedDay, screenPending, partialLog);
            _announced = false;
        }

        /// <summary>
        /// M.8 load of a save that predates the log: the log starts empty and
        /// is marked partial. A season already past its end on the calendar
        /// is closed silently (no card without its matches).
        /// </summary>
        public void RestoreLegacy(int lastEndedDay)
        {
            _ledger.Restore(null, -1, false, -1, false, true);
            _announced = false;
            ContractSO contract = _contracts != null ? _contracts.ActiveContract : null;
            if (contract != null && SeasonRule.IsComplete(contract.nextContract == null, contract.seasonEndMatches,
                    MatchCalendar.MatchesPlayedThrough(lastEndedDay, _contracts.Active)))
            {
                _ledger.Complete(lastEndedDay);
                _ledger.MarkScreenShown();
            }
        }

        /// <summary>Debug [N] (EconomyHud): ends the season now with the matches logged so far.</summary>
        public bool DebugCompleteNow()
        {
            int day = _timeSystem != null ? _timeSystem.CurrentDay : 0;
            return _ledger.Complete(day);
        }
    }
}
