using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Feeds the player HUD's tool block (M.10b): the grid cell under the
    /// crosshair ten times a second, the card's note for the held tool's
    /// item once a second. CPU grid only. Nothing is raised while the
    /// shown values stay the same.
    /// </summary>
    public sealed class ToolReadoutPublisher : MonoBehaviour
    {
        [SerializeField] private PitchController _pitch;
        [SerializeField] private ToolController _tools;
        [SerializeField] private InspectionController _inspection;
        [SerializeField] private TimeSystem _timeSystem;
        [SerializeField] private ToolReadoutEventChannelSO _channel;
        [SerializeField] private float _aimIntervalSeconds = 0.1f;
        [SerializeField] private float _areaIntervalSeconds = 1f;
        [Tooltip("How far ahead the grass height is read while the mower is held (m).")]
        [SerializeField] private float _mowerAimRangeM = 12f;

        private readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();
        private readonly System.Collections.Generic.List<Vector2Int> _cells = new System.Collections.Generic.List<Vector2Int>(128);
        private Camera _camera;
        private float _nextAim;
        private float _nextArea;
        private AreaMeasure _area;
        private int _areaTool = -1;
        private bool _announced;

        public ToolReadout Last { get; private set; }
        /// <summary>Cost of the last whole-pitch scan (debug HUD).</summary>
        public double LastScanMs { get; private set; }

        private void Update()
        {
            if (_pitch == null || _pitch.Grid == null || _tools == null || _tools.CurrentTool == null ||
                _inspection == null || _inspection.ActiveLeague == null)
            {
                return;
            }
            bool switched = _tools.CurrentToolIndex != _areaTool;
            float now = Time.unscaledTime;
            // Paused: the pitch stands still under the open panel.
            bool rescan = switched || (now >= _nextArea && (_timeSystem == null || !_timeSystem.Paused));
            if (!rescan && now < _nextAim)
            {
                return;
            }
            _nextAim = now + _aimIntervalSeconds;
            if (rescan)
            {
                _nextArea = now + _areaIntervalSeconds;
                _areaTool = _tools.CurrentToolIndex;
                _watch.Restart();
                _area = _inspection.MeasureItem(ItemFor((HeldTool)_areaTool), _tools.Liner.Strokes);
                LastScanMs = _watch.Elapsed.TotalMilliseconds;
            }
            Publish(Build());
        }

        private static InspectionItemKind ItemFor(HeldTool tool)
        {
            switch (tool)
            {
                case HeldTool.Mower: return InspectionItemKind.GrassHeight;
                case HeldTool.Hose:
                case HeldTool.Sprinkler: return InspectionItemKind.Moisture;
                case HeldTool.Fork: return InspectionItemKind.Damage;
                default: return InspectionItemKind.Lines;
            }
        }

        private ToolReadout Build()
        {
            InspectionStandard s = _inspection.ActiveStandard;
            var readout = new ToolReadout
            {
                Tool = (HeldTool)_tools.CurrentToolIndex,
                CardScore = _area.CardPoints,
                CardGrade = PitchInspection.GradeFor(_area.CardScore, s),
            };
            bool hasCell;
            CellState cell;
            switch (readout.Tool)
            {
                case HeldTool.Mower:
                    readout.TargetMin = Mathf.RoundToInt(s.IdealHeightMinMm);
                    readout.TargetMax = Mathf.RoundToInt(s.IdealHeightMaxMm);
                    hasCell = TryAimCell(_mowerAimRangeM, out cell, out _);
                    if (hasCell)
                    {
                        readout.Aim = ToolReadoutRules.StateFor(cell.GrassHeightMm, s.IdealHeightMinMm, s.IdealHeightMaxMm);
                        readout.AimValue = ToolReadoutRules.ShownValue(cell.GrassHeightMm, readout.Aim);
                    }
                    SetSafeCut(ref readout);
                    break;
                case HeldTool.Hose:
                    HoseTool hose = _tools.Hose;
                    readout.TargetMin = Mathf.RoundToInt(s.MoistureMin);
                    readout.TargetMax = Mathf.RoundToInt(s.MoistureMax);
                    readout.FlowLPerSec = hose.CurrentFlowLPerSec;
                    readout.PressureStep = hose.PressureStepIndex + 1;
                    readout.PressureSteps = hose.HoseDefinition.pressureStepsLPerSec.Length;
                    hasCell = TryAimCell(hose.HoseDefinition.maxRangeM, out cell, out _);
                    if (hasCell)
                    {
                        readout.AimValue = cell.Moisture;
                        readout.Aim = ToolReadoutRules.StateFor(cell.Moisture, s.MoistureMin, s.MoistureMax);
                    }
                    break;
                case HeldTool.Sprinkler:
                    SprinklerTool sprinkler = _tools.Sprinkler;
                    readout.TargetMin = Mathf.RoundToInt(s.MoistureMin);
                    readout.TargetMax = Mathf.RoundToInt(s.MoistureMax);
                    readout.InHand = sprinkler.InHand;
                    readout.Placed = sprinkler.Set.Placed.Count;
                    readout.CanPickUp = sprinkler.CanPickUp;
                    readout.HandlingPercent = Mathf.RoundToInt(sprinkler.Handling01 * 100f);
                    hasCell = TryAimCell(sprinkler.Kit.placeRangeM, out cell, out _);
                    if (hasCell)
                    {
                        readout.AimValue = cell.Moisture;
                        readout.Aim = ToolReadoutRules.StateFor(cell.Moisture, s.MoistureMin, s.MoistureMax);
                    }
                    break;
                case HeldTool.Fork:
                    RepairToolDefinitionSO fork = _tools.Repair.RepairDefinition;
                    hasCell = TryAimCell(fork.maxRangeM, out cell, out _);
                    if (hasCell)
                    {
                        readout.AimValue = cell.Damage;
                        readout.Aim = ToolReadoutRules.DamageState(cell.Damage, fork.reseedAboveDamage, s.DamageCellThreshold);
                    }
                    break;
            }
            return readout;
        }

        private Vector3 _lastPosition;

        /// <summary>
        /// One-third rule for the player (M.10d): the tallest blade in the
        /// strip ahead of the deck decides, so a cut the HUD calls safe never
        /// costs anything.
        /// </summary>
        private void SetSafeCut(ref ToolReadout readout)
        {
            MowerTool mower = _tools.Mower;
            ToolDefinitionSO d = mower.Definition;
            Transform player = _tools.transform;
            Vector3 deck = player.position + player.forward * d.mowForwardOffsetM;
            float tallest = CutStress.TallestAheadMm(_pitch.Grid, deck, player.forward, player.position - _lastPosition,
                d.safeCutLookAheadM, d.mowWidthM * 0.5f, _cells);
            _lastPosition = player.position;
            if (tallest <= 0f)
            {
                return;
            }
            float safe = CutStress.SafeStepMm(tallest, d.cutHeightStepsMm, d.ToCutStress());
            readout.SafeCutMm = Mathf.RoundToInt(safe);
            readout.CutTooDeep = mower.CurrentCutHeightMm < safe - 1e-3f;
            readout.CutMm = Mathf.RoundToInt(mower.CurrentCutHeightMm);
            readout.AdvisedCutMm = Mathf.RoundToInt(
                CutStress.AdvisedStepMm(safe, readout.TargetMin, readout.TargetMax, d.cutHeightStepsMm));
        }

        /// <summary>The grid cell the camera looks at, within the tool's reach.</summary>
        private bool TryAimCell(float rangeM, out CellState cell, out Vector3 hit)
        {
            cell = default;
            hit = default;
            if (_camera == null)
            {
                _camera = Camera.main;
            }
            if (_camera == null)
            {
                return false;
            }
            var ray = new Ray(_camera.transform.position, _camera.transform.forward);
            if (!RepairTool.TryGroundHit(ray, rangeM, out hit) ||
                !_pitch.Grid.TryWorldToCell(hit, out int x, out int y))
            {
                return false;
            }
            cell = _pitch.Grid.Cells[_pitch.Grid.IndexOf(x, y)];
            return true;
        }

        private void Publish(in ToolReadout readout)
        {
            if (_announced && readout.Equals(Last))
            {
                return;
            }
            _announced = true;
            Last = readout;
            if (_channel != null)
            {
                _channel.Raise(readout);
            }
        }
    }
}
