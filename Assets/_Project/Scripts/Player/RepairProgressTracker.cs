using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Pitch;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Player-facing repair progress (M.6 polish): while the divot fork is
    /// equipped, the CPU grid is scanned a few times a second for bald cells
    /// (damage above the fork's reseed threshold) and their spots, and the
    /// result goes out on OnRepairProgress — never a GPU readback. Progress
    /// is measured against the day's worst bald count (re-baselined every
    /// morning and whenever damage rises), so "%100" means today's spots are
    /// all repaired. Same pattern as MowProgressTracker.
    /// </summary>
    public sealed class RepairProgressTracker : MonoBehaviour
    {
        [SerializeField] private PitchController _pitch;
        [SerializeField] private ToolController _toolController;
        [SerializeField] private RepairProgressEventChannelSO _progressChannel;
        [SerializeField] private DayEndedEventChannelSO _dayEndedChannel;
        [SerializeField] private float _scanIntervalSeconds = 0.25f;

        private readonly BaldSpotCounter _counter = new BaldSpotCounter();
        private readonly System.Diagnostics.Stopwatch _stopwatch = new System.Diagnostics.Stopwatch();
        private float _timer;
        private bool _wasActive;
        private int _referenceBaldCells = -1;
        private int _lastBaldCells = -1;

        public RepairProgress Last { get; private set; }
        public double LastScanMs { get; private set; }

        private void OnEnable()
        {
            if (_dayEndedChannel != null)
            {
                _dayEndedChannel.Subscribe(OnDayEnded);
            }
        }

        private void OnDisable()
        {
            if (_dayEndedChannel != null)
            {
                _dayEndedChannel.Unsubscribe(OnDayEnded);
            }
        }

        /// <summary>M.8 save: the day's worst bald-cell count (the HUD percentage base); −1 = not taken yet.</summary>
        public int ReferenceBaldCells => _referenceBaldCells;

        /// <summary>M.8 load: keeps the repair percentage continuous across a mid-day save.</summary>
        public void RestoreReference(int referenceBaldCells)
        {
            _referenceBaldCells = referenceBaldCells;
            _lastBaldCells = -1;
        }

        private void OnDayEnded(DayReport report)
        {
            // Overnight erosion and matches change the pitch: re-baseline.
            _referenceBaldCells = -1;
            _lastBaldCells = -1;
            _timer = _scanIntervalSeconds; // rescan on the next frame
        }

        private void Update()
        {
            bool active = _toolController != null && _toolController.RepairActive &&
                          _pitch != null && _pitch.Grid != null;
            if (!active)
            {
                if (_wasActive)
                {
                    _wasActive = false;
                    Publish(new RepairProgress { Active = false });
                }
                return;
            }

            _timer += Time.deltaTime;
            if (_wasActive && _timer < _scanIntervalSeconds)
            {
                return;
            }
            _wasActive = true;
            _timer = 0f;
            Publish(Scan());
        }

        private RepairProgress Scan()
        {
            _stopwatch.Restart();
            PitchGrid grid = _pitch.Grid;
            int threshold = _toolController.Repair.RepairDefinition.reseedAboveDamage;
            BaldSpotCount count = _counter.Count(grid.Cells, grid.Width, grid.Height, threshold);
            _stopwatch.Stop();
            LastScanMs = _stopwatch.Elapsed.TotalMilliseconds;

            if (count.BaldCells > _referenceBaldCells)
            {
                _referenceBaldCells = count.BaldCells;
            }
            bool justCompleted = _lastBaldCells > 0 && count.BaldCells == 0;
            _lastBaldCells = count.BaldCells;

            return new RepairProgress
            {
                Active = true,
                BaldCells = count.BaldCells,
                BaldSpots = count.Spots,
                Progress01 = _referenceBaldCells <= 0 ? 1f : 1f - (float)count.BaldCells / _referenceBaldCells,
                JustCompleted = justCompleted,
            };
        }

        private void Publish(RepairProgress progress)
        {
            Last = progress;
            if (_progressChannel != null)
            {
                _progressChannel.Raise(progress);
            }
        }
    }
}
