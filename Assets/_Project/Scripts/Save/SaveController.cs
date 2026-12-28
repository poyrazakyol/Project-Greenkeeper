using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Pitch;
using Unity.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Save host of the Stadium scene (M.8, TDD §9). Gathers the game state
    /// on the main thread (CPU grid copy, ledger, contract, tools, player,
    /// GPU readback) and hands encoding + the atomic write to a worker task;
    /// OnSaveCompleted reports back on the main thread. On a Continue start
    /// it applies the decoded save in Start — ordered before every other
    /// Start (execution order) so contract, tools and the render bridge
    /// initialise from the loaded state, not the new-game defaults.
    ///
    /// Like the day-end pipeline it is an orchestrator: it references the
    /// systems it saves directly (same Gameplay assembly; 📌 TDD §2.3 puts a
    /// persistent SaveSystem in Boot — the single-scene game keeps it here).
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class SaveController : MonoBehaviour
    {
        [SerializeField] private SaveRegistrySO _registry;
        [SerializeField] private TimeSystem _timeSystem;
        [SerializeField] private PitchController _pitch;
        [SerializeField] private PitchRenderBridge _bridge;
        [SerializeField] private ToolController _tools;
        [SerializeField] private EconomyController _economy;
        [SerializeField] private ContractController _contracts;
        [Tooltip("M.8.5b season log. Optional (older test rigs).")]
        [SerializeField] private SeasonController _season;
        [SerializeField] private MatchController _match;
        [SerializeField] private FirstPersonController _player;
        [SerializeField] private MouseLook _look;
        [SerializeField] private RepairProgressTracker _repairTracker;
        [SerializeField] private MowCompletionCelebration _celebration;
        [Tooltip("M.10d: career seed, day plans, mole heaps.")]
        [SerializeField] private DayPlanController _dayPlans;
        [SerializeField] private SaveRequestEventChannelSO _saveRequestedChannel;
        [SerializeField] private SaveCompletedEventChannelSO _saveCompletedChannel;

        private Task<SaveOutcome> _writeTask;
        private string _slotPath;
        private float _playSeconds;
        private bool _reloadAfterWrite;

        public bool IsWriting => _writeTask != null;
        public bool HasOutcome { get; private set; }
        public SaveOutcome LastOutcome { get; private set; }
        /// <summary>The save applied at start (Continue), for the debug HUD; null on a new game.</summary>
        public SaveGame LoadedGame { get; private set; }
        public double LastApplyMs { get; private set; }
        public string SlotPath => _slotPath;

        private void Awake()
        {
            _slotPath = GameSession.SlotPath;
            if (GameSession.HasLastOutcome)
            {
                LastOutcome = GameSession.LastOutcome;
                HasOutcome = true;
            }
        }

        private void OnEnable()
        {
            if (_saveRequestedChannel != null)
            {
                _saveRequestedChannel.Subscribe(OnSaveRequested);
            }
        }

        private void OnDisable()
        {
            if (_saveRequestedChannel != null)
            {
                _saveRequestedChannel.Unsubscribe(OnSaveRequested);
            }
        }

        private void Start()
        {
            SaveGame game = GameSession.Mode == GameSession.StartMode.Continue ? GameSession.ConsumePending() : null;
            if (game != null)
            {
                Apply(game);
            }
        }

        private void Update()
        {
            _playSeconds += Time.unscaledDeltaTime;
            if (_writeTask != null && _writeTask.IsCompleted)
            {
                FinishWrite();
            }
        }

        private void OnApplicationQuit()
        {
            // Never let the process die mid-write (the temp file would be
            // dropped and the previous save kept — safe, but the work is lost).
            if (_writeTask != null)
            {
                _writeTask.Wait();
                FinishWrite();
            }
        }

        private void OnDestroy()
        {
            _writeTask?.Wait();
        }

        private void OnSaveRequested(SaveReason reason) => SaveNow(reason);

        /// <summary>
        /// Captures now (main thread: ~grid copy + GPU readback) and writes in
        /// the background. A previous write still running is finished first,
        /// so saves land in order.
        /// </summary>
        public void SaveNow(SaveReason reason)
        {
            if (_writeTask != null)
            {
                _writeTask.Wait();
                FinishWrite();
            }

            var watch = Stopwatch.StartNew();
            SaveGame game;
            try
            {
                game = Capture(reason);
            }
            catch (Exception e)
            {
                Debug.LogError("[Save] Capture failed: " + e);
                Complete(new SaveOutcome { Success = false, Reason = reason, Error = "Kayıt alınamadı: " + e.Message });
                return;
            }
            watch.Stop();

            var outcome = new SaveOutcome
            {
                Reason = reason,
                Day = game.State.day,
                CaptureMs = watch.Elapsed.TotalMilliseconds
            };
            string path = _slotPath;
            _writeTask = Task.Run(() => SaveCodec.Write(path, game, outcome));
        }

        /// <summary>Debug [F9]: save, then reload this scene in Continue mode from the written file.</summary>
        public void DebugSaveAndReload()
        {
            _reloadAfterWrite = true;
            SaveNow(SaveReason.Debug);
        }

        /// <summary>Blocks until the pending write (if any) is on disk — e.g. before leaving the scene.</summary>
        public void WaitForWrite()
        {
            if (_writeTask != null)
            {
                _writeTask.Wait();
                FinishWrite();
            }
        }

        private void FinishWrite()
        {
            SaveOutcome outcome = _writeTask.Result;
            _writeTask = null;
            Complete(outcome);
        }

        private void Complete(SaveOutcome outcome)
        {
            LastOutcome = outcome;
            HasOutcome = true;
            GameSession.RecordOutcome(outcome);
            if (outcome.Success)
            {
                Debug.Log($"[Save] {outcome.Reason} day {outcome.Day}: {outcome.FileBytes / 1024f:F0} KB " +
                          $"(grid {outcome.GridBytes / 1024f:F0} KB, gpu {outcome.GpuBytes / 1024f:F0} KB, strokes {outcome.StrokeBytes / 1024f:F0} KB, " +
                          $"state {outcome.StateBytes} B, grass detail {outcome.IncludedGrassDetail}) — capture {outcome.CaptureMs:F1} ms, write {outcome.WriteMs:F1} ms");
            }
            else
            {
                Debug.LogWarning("[Save] " + outcome.Error);
            }
            if (_saveCompletedChannel != null)
            {
                _saveCompletedChannel.Raise(outcome);
            }

            if (_reloadAfterWrite)
            {
                _reloadAfterWrite = false;
                if (outcome.Success)
                {
                    ReloadFromSlot();
                }
            }
        }

        private void ReloadFromSlot()
        {
            SaveReadResult read = SaveCodec.Load(_slotPath, _registry.BuildCompatibility(), out SaveGame game);
            if (!read.Ok)
            {
                Debug.LogWarning("[Save] Reload failed: " + SaveSlotStore.Describe(read.Error));
                return;
            }
            GameSession.StartContinue(game);
            SceneManager.LoadScene(gameObject.scene.name);
        }

        // ---------------- capture ----------------

        private SaveGame Capture(SaveReason reason)
        {
            if (reason != SaveReason.DayEnd)
            {
                _tools.ReleaseActiveUse(); // close an open liner stroke
            }
            bool dayEnd = reason == SaveReason.DayEnd;
            ContractInfo contract = _contracts.Active;

            var state = new SaveStateDto
            {
                day = _timeSystem.CurrentDay,
                time01 = _timeSystem.DayTime01,
                timeScaleIndex = _timeSystem.TimeScaleIndex,

                hasContract = _contracts.HasContract,
                contractId = SaveRegistrySO.IdOf(_contracts.ActiveContract),
                contractStartDay = contract.StartDay,
                contractIsPromotion = contract.IsPromotion,
                queuedContractId = SaveRegistrySO.IdOf(_contracts.QueuedContract),
                queuedIsPromotion = _contracts.QueuedIsPromotion,

                balance = _economy.Ledger.Balance,
                streak = _economy.Ledger.Streak,
                ownedMask = _economy.Ledger.OwnedMask,
                promotionQueued = _economy.PromotionQueued,

                mowerId = SaveRegistrySO.IdOf(_tools.Mower.Definition),
                linerId = SaveRegistrySO.IdOf(_tools.Liner.LinerDefinition),
                hoseId = SaveRegistrySO.IdOf(_tools.Hose.HoseDefinition),
                repairId = SaveRegistrySO.IdOf(_tools.Repair.RepairDefinition),
                selectedTool = _tools.CurrentToolIndex,
                mowerHeightStep = _tools.Mower.HeightStepIndex,
                basketFillL = _tools.Mower.BasketFillL,
                hosePressureStep = _tools.Hose.PressureStepIndex,

                playerPosition = _player.transform.position,
                playerYawDeg = _player.transform.eulerAngles.y,
                cameraPitchDeg = _look != null ? _look.PitchDeg : 0f,

                hasPlayedMatch = _match.HasPlayedMatch,
                lastMatch = SaveMatchReportDto.From(_match.LastReport),

                tickTimer = _pitch.TickTimer,
                moistureTime01 = _pitch.MoistureTime01,
                careerSeed = _dayPlans.CareerSeed,
                today = SaveDayPlanDto.From(_dayPlans.Today),
                tomorrow = SaveDayPlanDto.From(_dayPlans.Tomorrow),
                moleHeaps = SavePointDto.From(_dayPlans.MoleHeaps),
                fuelSeconds = _tools.Fuel.Seconds,
                stressWarned = _tools.StressWarned,
                sprinklerId = SaveRegistrySO.IdOf(_tools.Sprinkler.Kit),
                sprinklers = SavePointDto.From(_tools.Sprinkler.Set.Placed),
                sprinklerDebt = _tools.Sprinkler.Set.Debt,
                // A day-end save is the next morning: the HUD takes a fresh
                // repair baseline and the completion sting re-arms then.
                repairReferenceBaldCells = dayEnd || _repairTracker == null ? -1 : _repairTracker.ReferenceBaldCells,
                mowCelebrationFired = !dayEnd && _celebration != null && _celebration.Fired,

                season = CaptureSeason()
            };

            var meta = new SaveMetaDto
            {
                gameVersion = Application.version,
                savedAtUtc = DateTime.UtcNow.ToString("o"),
                reason = reason.ToString(),
                day = state.day,
                time01 = state.time01,
                balance = state.balance,
                tier = contract.Tier,
                clubName = contract.ClubName ?? "",
                playSeconds = _playSeconds,
                stadiumId = SaveRegistrySO.IdOf(_registry.stadium)
            };

            PitchGrid grid = _pitch.Grid;
            return new SaveGame
            {
                Meta = meta,
                State = state,
                GridWidth = grid.Width,
                GridHeight = grid.Height,
                CellSize = grid.CellSize,
                Cells = grid.Cells.ToArray(),
                Strokes = CopyStrokes(_tools.Liner.Strokes),
                Gpu = _bridge.CaptureSnapshot(),
                Photos = CapturePhotos()
            };
        }

        private List<SeasonPhoto> CapturePhotos()
        {
            var photos = new List<SeasonPhoto>(2);
            if (_season != null && !_season.FirstPhoto.IsEmpty)
            {
                photos.Add(_season.FirstPhoto);
                if (_season.LastPhoto.Day != _season.FirstPhoto.Day)
                {
                    photos.Add(_season.LastPhoto);
                }
            }
            return photos;
        }

        private SaveSeasonDto CaptureSeason()
        {
            if (_season == null)
            {
                return default;
            }
            SeasonLedger ledger = _season.Ledger;
            var matches = new List<SaveSeasonMatchDto>(ledger.Matches.Count);
            foreach (SeasonMatchEntry m in ledger.Matches)
            {
                matches.Add(SaveSeasonMatchDto.From(m));
            }
            return new SaveSeasonDto
            {
                version = SaveSeasonDto.CurrentVersion,
                matches = matches,
                promotionDay = ledger.PromotionDay,
                completed = ledger.Completed,
                completedDay = ledger.CompletedDay,
                screenPending = ledger.ScreenPending,
                partialLog = ledger.PartialLog
            };
        }

        private void ApplySeason(SaveStateDto s)
        {
            if (_season == null)
            {
                return;
            }
            SaveSeasonDto season = s.season;
            if (season.version <= 0)
            {
                // Pre-M.8.5b save: the last ended day is the one before the saved morning.
                _season.RestoreLegacy(s.day - 1);
                return;
            }
            var entries = new List<SeasonMatchEntry>(season.matches != null ? season.matches.Count : 0);
            if (season.matches != null)
            {
                foreach (SaveSeasonMatchDto m in season.matches)
                {
                    entries.Add(m.ToEntry());
                }
            }
            _season.Restore(entries, season.promotionDay, season.completed, season.completedDay,
                season.screenPending, season.partialLog);
        }

        private static List<LineStroke> CopyStrokes(IReadOnlyList<LineStroke> strokes)
        {
            var copy = new List<LineStroke>(strokes.Count);
            foreach (LineStroke stroke in strokes)
            {
                var clone = new LineStroke();
                clone.Points.AddRange(stroke.Points);
                copy.Add(clone);
            }
            return copy;
        }

        // ---------------- apply ----------------

        /// <summary>
        /// Puts a decoded save into the scene. Order matters: grid first (the
        /// bridge re-seeds from it in its Start), contract announcement before
        /// the ledger (acceptance resets the streak), tools before their Start.
        /// </summary>
        private void Apply(SaveGame game)
        {
            var watch = Stopwatch.StartNew();
            SaveStateDto s = game.State;

            NativeArray<CellState>.Copy(game.Cells, _pitch.Grid.Cells);
            _pitch.Grid.MarkMoistureDirty();
            _pitch.Grid.MarkDamageDirty();
            _pitch.RestoreTickState(s.tickTimer, s.moistureTime01);

            _timeSystem.Restore(s.day, s.time01, s.timeScaleIndex);

            if (s.hasContract)
            {
                _contracts.Restore(_registry.FindContract(s.contractId), s.contractStartDay, s.contractIsPromotion,
                    _registry.FindContract(s.queuedContractId), s.queuedIsPromotion);
            }
            // After the contract: a forecast that is missing is drawn with its calendar.
            _dayPlans.Restore(s.careerSeed, s.today.ToPlan(), s.tomorrow.ToPlan(), SavePointDto.ToPoints(s.moleHeaps));
            _economy.Restore(s.balance, s.streak, s.ownedMask, s.promotionQueued);
            ApplySeason(s); // after the contract: a legacy season reads the calendar
            if (_season != null && game.Photos != null && game.Photos.Count > 0)
            {
                _season.RestorePhotos(game.Photos[0], game.Photos[game.Photos.Count - 1]);
            }
            _match.Restore(s.hasPlayedMatch, s.lastMatch.ToReport());

            _tools.RestoreState(_registry.FindMower(s.mowerId), _registry.FindLiner(s.linerId),
                _registry.FindHose(s.hoseId), _registry.FindRepair(s.repairId), s.selectedTool,
                s.mowerHeightStep, s.basketFillL, s.fuelSeconds, s.hosePressureStep, game.Strokes,
                _registry.FindSprinkler(s.sprinklerId), SavePointDto.ToPoints(s.sprinklers), s.sprinklerDebt, s.stressWarned);

            _player.Teleport(s.playerPosition, s.playerYawDeg);
            if (_look != null)
            {
                _look.SetPitch(s.cameraPitchDeg);
            }
            if (_repairTracker != null)
            {
                _repairTracker.RestoreReference(s.repairReferenceBaldCells);
            }
            if (_celebration != null)
            {
                _celebration.RestoreFired(s.mowCelebrationFired);
            }

            if (game.Gpu != null)
            {
                _bridge.SetPendingSnapshot(game.Gpu);
            }
            _playSeconds = game.Meta.playSeconds;
            LoadedGame = game;
            watch.Stop();
            LastApplyMs = watch.Elapsed.TotalMilliseconds;
            Debug.Log($"[Save] Loaded day {s.day} ({game.FileBytes / 1024f:F0} KB{(game.FromBackup ? ", from backup" : "")}): " +
                      $"decode {game.DecodeMs:F1} ms, apply {LastApplyMs:F1} ms (GPU upload follows in the bridge's Start).");
        }
    }
}
