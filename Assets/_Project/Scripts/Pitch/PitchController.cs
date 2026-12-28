using System.Diagnostics;
using Greenkeeper.Core;
using UnityEngine;

namespace Greenkeeper.Pitch
{
    /// <summary>
    /// Scene host of the CPU pitch grid: owns allocation/disposal and runs the
    /// 4 Hz in-day tick (TDD §3.4). Tick cost is measured every tick and
    /// exposed read-only for the perf HUD (budget: 0.5 ms, TDD §1.3).
    /// </summary>
    public sealed class PitchController : MonoBehaviour
    {
        [SerializeField] private StadiumDefinitionSO _stadium;
        [Tooltip("Core time service: the tick follows GAME time (accelerable), not real time. Optional — falls back to real time when absent.")]
        [SerializeField] private TimeSystem _timeSystem;
        [SerializeField] private float _tickIntervalSeconds = 0.25f;

        [Tooltip("In-day moisture diffusion strength per tick (TDD §3.4 irrigation spread). 0 disables it.")]
        [Range(0f, 1f)]
        [SerializeField] private float _moistureDiffusionRate = 0.12f;

        public PitchGrid Grid { get; private set; }
        public StadiumDefinitionSO Stadium => _stadium;
        public double LastTickMs { get; private set; }
        public long TickCount { get; private set; }

        private readonly Stopwatch _stopwatch = new Stopwatch();
        private float _tickTimer;
        // Weather of the day (M.10d): set by the day plan host; no change without it.
        private readonly DayMoisture _dayMoisture = new DayMoisture();
        private readonly int[] _moistureDelta = new int[DayMoisture.ClassCount];
        private byte[] _moistureClasses;
        private float _moistureTime01;
        // Managed double buffer for the diffusion stencil (no per-access
        // NativeArray safety checks — see PitchMoistureSim).
        private byte[] _moistureBefore;
        private byte[] _moistureAfter;
        private byte[] _moistureFinished;

        private void Awake()
        {
            Grid = PitchGrid.CreateCentered(_stadium);
            PitchGridInitializer.Initialize(Grid, _stadium.ToInitParams());
            _moistureBefore = new byte[Grid.CellCount];
            _moistureAfter = new byte[Grid.CellCount];
            _moistureFinished = new byte[Grid.CellCount];
            _moistureClasses = new byte[Grid.CellCount];
        }

        /// <summary>
        /// Today's evaporation and rain (M.10d). Daily totals, spread over the
        /// time of day, so they do not depend on the day length. A change in
        /// the middle of a day (debug) counts from now on.
        /// </summary>
        public void SetDayMoisture(in DayMoistureParams p) => _dayMoisture.Configure(p);

        /// <summary>Shade and drainage class of every cell (PitchClimateMap).</summary>
        public void SetMoistureClasses(byte[] classes) => _moistureClasses = classes;

        /// <summary>New morning: nothing of the day's moisture change has happened yet.</summary>
        public void BeginMoistureDay() => _moistureTime01 = 0f;

        /// <summary>Share of today's rain that has fallen (debug view).</summary>
        public float RainFallen01 => _dayMoisture.RainFallen01(_moistureTime01);

        private void Update()
        {
            _tickTimer += _timeSystem != null ? _timeSystem.ScaledDeltaTime : Time.deltaTime;
            while (_tickTimer >= _tickIntervalSeconds)
            {
                _tickTimer -= _tickIntervalSeconds;
                RunTick();
            }
        }

        private void RunTick()
        {
            _stopwatch.Restart();
            // Whole moisture units per cell class since the last tick; most
            // ticks change nothing, then the pass only takes the snapshot.
            float time01 = _timeSystem != null ? _timeSystem.DayTime01 : _moistureTime01;
            bool weatherMoved = _dayMoisture.Fill(_moistureDelta, _moistureTime01, time01);
            _moistureTime01 = time01;
            var cells = Grid.Cells;
            bool diffuse = _moistureDiffusionRate > 0f;
            for (int i = 0; i < cells.Length; i++)
            {
                CellState cell = cells[i];
                if (weatherMoved)
                {
                    cell = PitchTick.Step(cell, _moistureDelta[_moistureClasses[i]]);
                    cells[i] = cell;
                }
                // Snapshot for the diffusion stencil, folded into this pass so
                // it costs no extra NativeArray access.
                _moistureBefore[i] = cell.Moisture;
            }
            int diffusedCells = 0;
            if (diffuse)
            {
                // Irrigation spread (TDD §3.4): softens spray edges, bleeds
                // over-watered spots. Only changed cells are written back.
                PitchMoistureSim.Diffuse(_moistureBefore, _moistureAfter, Grid.Width, Grid.Height, _moistureDiffusionRate);
                diffusedCells = PitchMoistureSim.ApplyMoisture(cells, _moistureBefore, _moistureAfter);
            }
            // TDD §3.4: flag the visual tint refresh only when moisture moved.
            if (weatherMoved || diffusedCells > 0)
            {
                Grid.MarkMoistureDirty();
            }
            _stopwatch.Stop();

            LastTickMs = _stopwatch.Elapsed.TotalMilliseconds;
            TickCount++;
        }

        /// <summary>
        /// The day is over or ended early (M.10d): the drying and the rain of
        /// the hours that are left happen now, before the inspector looks.
        /// Sprinklers and the hose do not run in them. Afterwards the day has
        /// no moisture change left, so a second call does nothing.
        /// </summary>
        public void FinishMoistureDay()
        {
            SnapshotMoisture();
            float length = _timeSystem != null ? _timeSystem.DayLengthSeconds : 0f;
            float now01 = _timeSystem != null ? _timeSystem.DayTime01 : _moistureTime01;
            System.Array.Copy(_moistureBefore, _moistureFinished, _moistureBefore.Length);
            PitchMoistureSim.FinishDay(_moistureFinished, _moistureAfter, _moistureClasses, _moistureDelta, _dayMoisture,
                Grid.Width, Grid.Height, _moistureTime01, now01, _tickTimer, _tickIntervalSeconds, length, _moistureDiffusionRate);
            _moistureTime01 = 1f;
            _tickTimer = 0f;
            if (PitchMoistureSim.ApplyMoisture(Grid.Cells, _moistureBefore, _moistureFinished) > 0)
            {
                Grid.MarkMoistureDirty();
            }
        }

        private void SnapshotMoisture()
        {
            var cells = Grid.Cells;
            for (int i = 0; i < cells.Length; i++)
            {
                _moistureBefore[i] = cells[i].Moisture;
            }
        }

        /// <summary>M.8 save: game seconds to the next tick, and the time of day up to which the weather is applied.</summary>
        public float TickTimer => _tickTimer;
        public float MoistureTime01 => _moistureTime01;

        /// <summary>M.8 load: resumes the in-day tick exactly where the save left it.</summary>
        public void RestoreTickState(float tickTimer, float moistureTime01)
        {
            _tickTimer = Mathf.Max(0f, tickTimer);
            _moistureTime01 = Mathf.Clamp01(moistureTime01);
        }

        private void OnDestroy()
        {
            Grid?.Dispose();
        }
    }
}
