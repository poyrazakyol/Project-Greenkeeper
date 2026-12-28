using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Player-side tool host (TDD §4.1): owns the tool lifecycle, builds a
    /// ToolContext per frame and routes input to the current tool. M.2 adds a
    /// second tool (liner); Q (ToolWheel) cycles mower↔liner — a real radial
    /// wheel + OnToolChanged channel arrive at M.9. M.6: fourth tool (divot
    /// fork), Q cycles Mower → Liner → Hose → Repair and keys 1–4 select
    /// directly. Scene references
    /// (_pitch/_bridge) are wired on the scene instance by the builder.
    /// </summary>
    [RequireComponent(typeof(PlayerInputProvider))]
    public sealed class ToolController : MonoBehaviour
    {
        [SerializeField] private PitchController _pitch;
        [SerializeField] private PitchRenderBridge _bridge;
        [SerializeField] private ToolDefinitionSO _mowerDefinition;
        [SerializeField] private LinerToolDefinitionSO _linerDefinition;
        [SerializeField] private HoseToolDefinitionSO _hoseDefinition;
        [Tooltip("M.6 divot fork.")]
        [SerializeField] private RepairToolDefinitionSO _repairDefinition;
        [Header("Divot fork visual (M.6)")]
        [Tooltip("Fork root (tine tips) in the player's hand, local to the player.")]
        [SerializeField] private Vector3 _forkHandLocalPosition = new Vector3(0.3f, 0.25f, 1.0f);
        [Tooltip("Fork tilt in hand (deg about X; negative leans the handle back to the hand, tines forward-down).")]
        [SerializeField] private float _forkHandTiltDeg = -40f;
        [Tooltip("Depth the tines sink per poke while repairing (m).")]
        [SerializeField] private float _forkPokeDepthM = 0.12f;
        [Tooltip("Wind-up height above the aim point before each stab (m).")]
        [SerializeField] private float _forkPokeLiftM = 0.08f;
        [Tooltip("Overshoot above the aim point when the fork is pulled out (m).")]
        [SerializeField] private float _forkPokeRecoilM = 0.04f;
        [SerializeField] private float _forkPokePeriodSeconds = 0.45f;
        [Tooltip("Announces the equipped tool's line guidance strength (0 when it is not a liner) — M.3.5.")]
        [SerializeField] private FloatEventChannelSO _lineGuidanceChannel;
        [Tooltip("M.5b: shop purchases arrive here; the payload is the upgrade's tool definition.")]
        [SerializeField] private ToolUpgradeEventChannelSO _toolUpgradedChannel;
        [Tooltip("M.8.5a: announces the mower cut height while the mower is selected (player HUD cut line).")]
        [SerializeField] private MowerCutEventChannelSO _mowerCutChannel;

        [Header("Fuel and weather (M.10d)")]
        [SerializeField] private FuelTanksSO _fuelTanks;
        [Tooltip("Today's weather (wet clippings); a new day fills the tank.")]
        [SerializeField] private DayConditionsEventChannelSO _dayConditionsChannel;
        [Tooltip("Fuel point at the shed; scene object, wired on the instance.")]
        [SerializeField] private Transform _fuelPoint;

        [Tooltip("Ideal lines for the laser liner.")]
        [SerializeField] private LineLayoutSO _lineLayout;

        [Header("Goal clearance (M.10c, model only)")]
        [Tooltip("Pitch size the goals stand on.")]
        [SerializeField] private StadiumDefinitionSO _stadium;
        [Tooltip("Farthest the tool model slides sideways to clear a goal post (m).")]
        [SerializeField, Min(0f)] private float _goalMaxSideM = 0.7f;
        [Tooltip("Farthest the tool model is pulled toward the player at a net (m); beyond it the player is pushed back.")]
        [SerializeField, Min(0f)] private float _goalMaxBackM = 0.8f;
        [Tooltip("Speed of that push (m/s).")]
        [SerializeField, Min(0f)] private float _goalPushSpeed = 8f;
        [Tooltip("How fast the tool model slides (1/s).")]
        [SerializeField, Min(1f)] private float _goalSlideRate = 18f;

        public MowerTool Mower { get; private set; }
        public LinerTool Liner { get; private set; }
        public HoseTool Hose { get; private set; }
        public RepairTool Repair { get; private set; }
        /// <summary>M.10d: fifth slot, closed until a kit is owned.</summary>
        public SprinklerTool Sprinkler { get; private set; }
        public ITool CurrentTool { get; private set; }
        public bool MowerActive => CurrentTool == Mower;
        public bool LinerActive => CurrentTool == Liner;
        public bool HoseActive => CurrentTool == Hose;
        public bool RepairActive => CurrentTool == Repair;
        public bool SprinklerActive => CurrentTool == Sprinkler;
        /// <summary>World position where the water leaves the hose (WorkFx, M.10b).</summary>
        public Vector3 HoseNozzle => _hoseVisual != null
            ? _hoseVisual.TransformPoint(HoseTipLocal)
            : transform.position + Vector3.up * 1.25f;
        private static readonly Vector3 HoseTipLocal = new Vector3(0f, 0.05f, 0.2f);

        /// <summary>
        /// M.8.5a: a push tool (mower or liner) is equipped and its trigger is
        /// held — the player walks (MoveSpeedRule), sprint is ignored.
        /// </summary>
        /// <summary>An empty tank does not hold the player back: the walk to the shed may be a run (M.10d).</summary>
        public bool IsPushToolInUse =>
            _input != null && ((CurrentTool == Mower && !Mower.FuelEmpty) || CurrentTool == Liner) && _input.UseTool.IsPressed();

        /// <summary>Tank of the owned mower (M.10d; save, HUD).</summary>
        public FuelTank Fuel => Mower.Fuel;
        /// <summary>Progress of the running refuel hold, 0 = not refuelling.</summary>
        public float Refuel01 => _service.RefuelProgress01;
        /// <summary>Tanks filled at the shed since the scene started (verification drivers).</summary>
        public int Refuels { get; private set; }
        private readonly MowerServiceHold _service = new MowerServiceHold();
        private int _conditionsDay = -1;

        /// <summary>The one-time warning about a cut that was too deep has been shown (save).</summary>
        public bool StressWarned { get; private set; }

        private MowerCutInfo _lastCut;
        private bool _cutAnnounced;

        /// <summary>True on the frame the fork poke reaches full depth (M.6 polish) — the poke sound fires here.</summary>
        public bool ForkStruckThisFrame { get; private set; }

        /// <summary>Seconds per fork poke cycle (visual + sound cadence).</summary>
        public float ForkPokePeriodSeconds => _forkPokePeriodSeconds;

        private float _forkPokeTime;
        /// <summary>M.5b: walk/sprint multiplier of the equipped tool's definition (Pro equipment pushes easier).</summary>
        public float CurrentMoveSpeedMultiplier =>
            CurrentTool == Mower ? Mower.Definition.moveSpeedMultiplier
            : CurrentTool == Liner ? Liner.LinerDefinition.moveSpeedMultiplier
            : CurrentTool == Hose ? Hose.HoseDefinition.moveSpeedMultiplier
            : CurrentTool == Repair ? Repair.RepairDefinition.moveSpeedMultiplier : 1f;
        public string CurrentToolName =>
            CurrentTool == Mower ? "Mower" : CurrentTool == Liner ? "Liner" : CurrentTool == Hose ? "Hose"
            : CurrentTool == Repair ? "Repair" : "Sprinkler";

        private PlayerInputProvider _input;
        private ITool[] _tools;
        private int _currentIndex;
        private Transform _mowerVisual;
        private Transform _linerVisual;
        private Transform _hoseVisual;
        private Transform _repairVisual;
        private Transform _sprinklerVisual;
        private Camera _camera;
        // Goal clearance: rest position and outline of each tool model in player space.
        private readonly Vector3[] _restPositions = new Vector3[5];
        private readonly Rect[] _footprints = new Rect[5];
        private ToolClearance _clearance;
        private Vector3 _goalOffset;
        private FirstPersonController _body;
        // Base models (M.5b): an upgrade without its own model keeps these.
        private GameObject _baseMowerPrefab;
        private GameObject _baseLinerPrefab;
        private GameObject _baseHosePrefab;

        private void Awake()
        {
            _input = GetComponent<PlayerInputProvider>();
            _body = GetComponent<FirstPersonController>();
            _clearance = new ToolClearance(_goalMaxSideM, _goalMaxBackM);
            // Constructed in Awake (needs only the SOs) so sibling components
            // (MowerAudio, CameraFeel) can rely on the tools being non-null in
            // their Start — Unity runs all Awakes before any Start, while the
            // order of Starts on one GameObject is undefined.
            Mower = new MowerTool(_mowerDefinition) { Fuel = new FuelTank(TankSeconds(_mowerDefinition)) };
            Liner = new LinerTool(_linerDefinition);
            Hose = new HoseTool(_hoseDefinition);
            Repair = new RepairTool(_repairDefinition);
            Sprinkler = new SprinklerTool();
            Liner.Guide = _lineLayout != null ? _lineLayout.BuildIdeal() : null;
            _tools = new ITool[] { Mower, Liner, Hose, Repair, Sprinkler };
            CurrentTool = Mower;
            _baseMowerPrefab = _mowerDefinition.modelPrefab;
            _baseLinerPrefab = _linerDefinition.modelPrefab;
            _baseHosePrefab = _hoseDefinition.modelPrefab;
        }

        private void OnEnable()
        {
            if (_toolUpgradedChannel != null)
            {
                _toolUpgradedChannel.Subscribe(OnToolUpgraded);
            }
            if (_dayConditionsChannel != null)
            {
                _dayConditionsChannel.Subscribe(OnDayConditions);
            }
        }

        private void OnDisable()
        {
            if (_toolUpgradedChannel != null)
            {
                _toolUpgradedChannel.Unsubscribe(OnToolUpgraded);
            }
            if (_dayConditionsChannel != null)
            {
                _dayConditionsChannel.Unsubscribe(OnDayConditions);
            }
        }

        private float TankSeconds(ToolDefinitionSO mower) => _fuelTanks != null ? _fuelTanks.SecondsFor(mower) : 0f;

        /// <summary>The weather of the day; every new morning starts with a full tank.</summary>
        private void OnDayConditions(DayConditions conditions)
        {
            Mower.ClippingsMultiplier = Mathf.Max(0f, conditions.ClippingsMultiplier);
            if (conditions.Today.Day != _conditionsDay)
            {
                _conditionsDay = conditions.Today.Day;
                Mower.Fuel.Refill();
                Sprinkler.Set.Clear(); // collected in the evening
            }
        }

        /// <summary>
        /// M.5b shop upgrade: swaps the matching tool's stats in place (tool
        /// state — basket, cut step, strokes — survives) and rebuilds its
        /// model. An upgrade without its own model keeps the base model
        /// (ToolVisualResolver).
        /// </summary>
        private void OnToolUpgraded(ScriptableObject upgrade)
        {
            Transform shown = VisualOf(_currentIndex);
            if (shown != null)
            {
                shown.localPosition = _restPositions[_currentIndex]; // measured again below
                _goalOffset = Vector3.zero;
            }
            switch (upgrade)
            {
                case ToolDefinitionSO mower:
                    Mower.SetDefinition(mower);
                    Mower.Fuel.SetCapacity(TankSeconds(mower));
                    _mowerVisual = RebuildVisual(_mowerVisual, BuildMowerVisual);
                    break;
                case LinerToolDefinitionSO liner:
                    Liner.SetDefinition(liner);
                    _linerVisual = RebuildVisual(_linerVisual, BuildLinerVisual);
                    RaiseLineGuidance();
                    break;
                case HoseToolDefinitionSO hose:
                    Hose.SetDefinition(hose);
                    _hoseVisual = RebuildVisual(_hoseVisual, BuildHoseVisual);
                    break;
                case RepairToolDefinitionSO fork:
                    Repair.SetDefinition(fork);
                    _repairVisual = RebuildVisual(_repairVisual, BuildRepairVisual);
                    break;
                case SprinklerDefinitionSO kit:
                    Sprinkler.SetKit(kit);
                    if (_sprinklerVisual != null)
                    {
                        Destroy(_sprinklerVisual.gameObject);
                    }
                    _sprinklerVisual = _repairVisual != null ? BuildSprinklerVisual() : null; // null before Start
                    break;
                default:
                    Debug.LogWarning("[ToolController] Unknown upgrade type: " + (upgrade != null ? upgrade.GetType().Name : "null"));
                    return;
            }
            MeasureVisuals();
            ApplyVisualForCurrentTool();
        }

        private Transform RebuildVisual(Transform old, System.Func<Transform> build)
        {
            // Visuals are only built in Start; an upgrade before that just
            // changes the definitions Start will read.
            if (old == null)
            {
                return null;
            }
            Destroy(old.gameObject);
            return build();
        }

        private Transform VisualOf(int index) =>
            index == 0 ? _mowerVisual : index == 1 ? _linerVisual : index == 2 ? _hoseVisual
            : index == 3 ? _repairVisual : _sprinklerVisual;

        /// <summary>
        /// Rest position and outline of every tool model, for the goal
        /// clearance. The models must be at rest (no goal offset applied).
        /// </summary>
        private void MeasureVisuals()
        {
            for (int i = 0; i < _footprints.Length; i++)
            {
                Transform visual = VisualOf(i);
                if (visual == null)
                {
                    continue;
                }
                _restPositions[i] = i == 3 ? _forkHandLocalPosition : visual.localPosition;
                _footprints[i] = MeasureFootprint(transform, visual);
            }
        }

        /// <summary>Outline of a tool model on the ground in player space: x sideways, y forward (m).</summary>
        public static Rect MeasureFootprint(Transform player, Transform visual)
        {
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (Renderer part in visual.GetComponentsInChildren<Renderer>(true))
            {
                Bounds b = part.localBounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z);
                    Vector3 p = player.InverseTransformPoint(part.transform.TransformPoint(corner));
                    min = Vector2.Min(min, new Vector2(p.x, p.z));
                    max = Vector2.Max(max, new Vector2(p.x, p.z));
                }
            }
            return min.x > max.x ? new Rect() : Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>
        /// Slides the tool model clear of the goal's posts and nets, after the
        /// player moved. The tool's own position (what it cuts or paints) is
        /// untouched. A fork planted on the turf stays at its aim point.
        /// </summary>
        private void LateUpdate()
        {
            Transform visual = VisualOf(_currentIndex);
            if (visual == null || _stadium == null || (RepairActive && Repair.IsRepairing))
            {
                _goalOffset = Vector3.zero;
                return;
            }
            ToolClearance.Result clear = _clearance.Resolve(transform.position, transform.forward,
                _footprints[_currentIndex], _stadium.pitchLengthM * 0.5f);
            if (clear.PlayerPush != Vector3.zero && _body != null)
            {
                _body.Push(Vector3.ClampMagnitude(clear.PlayerPush, _goalPushSpeed * Time.deltaTime));
            }
            _goalOffset = Vector3.Lerp(_goalOffset, clear.LocalOffset, 1f - Mathf.Exp(-_goalSlideRate * Time.deltaTime));
            if (_goalOffset.sqrMagnitude < 1e-6f)
            {
                _goalOffset = Vector3.zero;
            }
            visual.localPosition = _restPositions[_currentIndex] + _goalOffset;
        }

        private void Start()
        {
            // Equip stays in Start: the context touches scene-wired Pitch
            // components whose own Awakes must have run.
            _mowerVisual = BuildMowerVisual();
            _linerVisual = BuildLinerVisual();
            _hoseVisual = BuildHoseVisual();
            _repairVisual = BuildRepairVisual();
            _sprinklerVisual = BuildSprinklerVisual();
            MeasureVisuals();
            CurrentTool.OnEquip(BuildContext());
            ApplyVisualForCurrentTool();
            RaiseLineGuidance();
            RaiseMowerCut();
        }

        /// <summary>
        /// M.8.5a: publishes the mower cut state when it changed (tool
        /// switch, scroll, upgrade, load) — checked once per frame, so every
        /// source of change is covered without hooks in each path.
        /// M.9-UI: also the basket fill (whole-percent steps) for the player HUD.
        /// </summary>
        private void RaiseMowerCut()
        {
            var info = new MowerCutInfo
            {
                MowerSelected = MowerActive,
                CutMm = Mower.CurrentCutHeightMm,
                BasketFill01 = Mower.BasketFill01,
                BasketFull = Mower.BasketFull,
                HasFuel = !Fuel.IsUnlimited,
                FuelSeconds = Fuel.Seconds,
                Fuel01 = Fuel.Fill01,
                FuelLow = _fuelTanks != null && Fuel.Seconds <= _fuelTanks.warningSeconds,
                FuelEmpty = Fuel.IsEmpty,
                CanRefuel = MowerActive && MowerServiceHold.CanRefuel(Mower, AtFuelPoint),
                Refuel01 = _service.RefuelProgress01,
                FirstStress = Mower.StressedTurf && !StressWarned,
            };
            StressWarned |= info.FirstStress;
            // Whole percents and seconds only: no per-frame events while mowing.
            if (_cutAnnounced && info.SameOnHud(_lastCut))
            {
                return;
            }
            _lastCut = info;
            _cutAnnounced = true;
            if (_mowerCutChannel != null)
            {
                _mowerCutChannel.Raise(info);
            }
        }

        private void Update()
        {
            ToolContext ctx = BuildContext();

            if (_input.ToolWheel.WasPressedThisFrame())
            {
                CycleTool(ctx);
            }
            for (int slot = 0; slot < _input.ToolSlots.Length && slot < _tools.Length; slot++)
            {
                if (_input.ToolSlots[slot].WasPressedThisFrame())
                {
                    SelectTool(slot, ctx);
                    break;
                }
            }

            if (MowerActive)
            {
                UpdateMowerInput(ctx);
            }
            else if (HoseActive)
            {
                float scroll = _input.HeightAdjust.ReadValue<float>();
                if (scroll > 0.01f)
                {
                    Hose.CyclePressure(1);
                }
                else if (scroll < -0.01f)
                {
                    Hose.CyclePressure(-1);
                }
            }

            if (_input.UseTool.IsPressed())
            {
                CurrentTool.OnUseHeld(ctx, Time.deltaTime);
            }
            else if (_input.UseTool.WasReleasedThisFrame())
            {
                CurrentTool.OnUseReleased(ctx);
            }

            if (RepairActive)
            {
                if (!_input.UseTool.IsPressed())
                {
                    Repair.UpdateAim(ctx); // HUD readout while just looking
                }
                UpdateForkVisual();
            }
            if (SprinklerActive)
            {
                if (!_input.UseTool.IsPressed())
                {
                    Sprinkler.UpdateAim(ctx);
                }
                Sprinkler.TickPickUp(ctx, _input.Interact.IsPressed() && !_input.UseTool.IsPressed(), Time.deltaTime);
                if (_sprinklerVisual != null)
                {
                    _sprinklerVisual.gameObject.SetActive(Sprinkler.InHand > 0); // empty hands: all are out
                }
            }
            RaiseMowerCut();
        }

        /// <summary>M.8 save: 0 Mower, 1 Liner, 2 Hose, 3 Repair, 4 Sprinkler.</summary>
        public int CurrentToolIndex => _currentIndex;

        /// <summary>
        /// M.8 load, before Start: owned definitions (upgrades included), the
        /// selected tool and the per-tool settings, plus the liner's stroke
        /// record. Start then builds the right models, equips the selected
        /// tool and announces its line guidance as usual.
        /// </summary>
        public void RestoreState(ToolDefinitionSO mower, LinerToolDefinitionSO liner, HoseToolDefinitionSO hose,
            RepairToolDefinitionSO repair, int selectedIndex, int mowerHeightStep, float basketFillL, float fuelSeconds,
            int hosePressureStep, System.Collections.Generic.IEnumerable<LineStroke> strokes,
            SprinklerDefinitionSO sprinklerKit, System.Collections.Generic.IEnumerable<Vector2> sprinklers, float sprinklerDebt,
            bool stressWarned)
        {
            StressWarned = stressWarned;
            Mower.SetDefinition(mower);
            Liner.SetDefinition(liner);
            Hose.SetDefinition(hose);
            Repair.SetDefinition(repair);
            Sprinkler.SetKit(sprinklerKit);
            Sprinkler.Set.Restore(sprinklerKit != null ? sprinklers : null, sprinklerDebt);
            Mower.RestoreRuntime(mowerHeightStep, basketFillL);
            Mower.Fuel.SetCapacity(TankSeconds(mower));
            if (fuelSeconds < 0f)
            {
                Mower.Fuel.Refill(); // saves from before the fuel (SaveStateDto.FullTank)
            }
            else
            {
                Mower.Fuel.Restore(fuelSeconds);
            }
            Hose.RestorePressureStep(hosePressureStep);
            Liner.RestoreStrokes(strokes);
            _currentIndex = Mathf.Clamp(selectedIndex, 0, _tools.Length - 1);
            if (!CanSelect(_currentIndex))
            {
                _currentIndex = 0;
            }
            CurrentTool = _tools[_currentIndex];
        }

        /// <summary>
        /// Ends the current use as if the trigger was released (closes an
        /// open liner stroke). Called before a modal screen suspends input,
        /// because a suspended action never reports its release.
        /// </summary>
        public void ReleaseActiveUse()
        {
            CurrentTool?.OnUseReleased(BuildContext());
        }

        private void UpdateMowerInput(in ToolContext ctx)
        {
            float scroll = _input.HeightAdjust.ReadValue<float>();
            if (scroll > 0.01f)
            {
                Mower.CycleHeightStep(1);
            }
            else if (scroll < -0.01f)
            {
                Mower.CycleHeightStep(-1);
            }

            if (_service.Tick(Mower, _input.Interact.WasPressedThisFrame(), _input.Interact.IsPressed(), AtFuelPoint,
                Time.deltaTime, _fuelTanks != null ? _fuelTanks.refuelHoldSeconds : 0f))
            {
                Refuels++;
            }
        }

        /// <summary>The player stands at the fuel point in front of the shed.</summary>
        public bool AtFuelPoint
        {
            get
            {
                if (_fuelPoint == null || _fuelTanks == null)
                {
                    return false;
                }
                Vector3 away = _fuelPoint.position - transform.position;
                away.y = 0f;
                return away.sqrMagnitude <= _fuelTanks.reachM * _fuelTanks.reachM;
            }
        }

        private void CycleTool(in ToolContext ctx)
        {
            int next = (_currentIndex + 1) % _tools.Length;
            SelectTool(CanSelect(next) ? next : (next + 1) % _tools.Length, ctx);
        }

        /// <summary>The sprinkler slot opens with the first kit (M.10d).</summary>
        private bool CanSelect(int index) => _tools[index] != Sprinkler || Sprinkler.Owned;

        /// <summary>
        /// Equips tool <paramref name="index"/> (0 Mower, 1 Liner, 2 Hose, 3
        /// Repair, 4 Sprinkler) — keys 1–5 and the Q cycle share this path.
        /// Re-selecting the equipped tool does nothing.
        /// </summary>
        public void SelectTool(int index) => SelectTool(index, BuildContext());

        public void SelectTool(int index, in ToolContext ctx)
        {
            if (index < 0 || index >= _tools.Length || index == _currentIndex || !CanSelect(index))
            {
                return;
            }
            CurrentTool.OnUseReleased(ctx); // close any active stroke
            CurrentTool.OnUnequip();
            _service.Cancel(Mower);
            _currentIndex = index;
            CurrentTool = _tools[_currentIndex];
            CurrentTool.OnEquip(ctx);
            _goalOffset = Vector3.zero;
            ApplyVisualForCurrentTool();
            RaiseLineGuidance();
        }

        /// <summary>
        /// Line guidance is a stat of the liner equipment (GDD §4.2): the
        /// ghost overlay shows only while a liner is equipped, as strong as
        /// that liner's definition says. Pitch listens on the channel.
        /// </summary>
        private void RaiseLineGuidance()
        {
            if (_lineGuidanceChannel != null)
            {
                _lineGuidanceChannel.Raise(CurrentTool == Liner ? Liner.LinerDefinition.guidanceStrength01 : 0f);
            }
        }

        private void ApplyVisualForCurrentTool()
        {
            if (_mowerVisual != null)
            {
                _mowerVisual.gameObject.SetActive(CurrentTool == Mower);
            }
            if (_linerVisual != null)
            {
                _linerVisual.gameObject.SetActive(CurrentTool == Liner);
            }
            if (_hoseVisual != null)
            {
                _hoseVisual.gameObject.SetActive(CurrentTool == Hose);
            }
            if (_repairVisual != null)
            {
                _repairVisual.gameObject.SetActive(CurrentTool == Repair);
            }
            if (_sprinklerVisual != null)
            {
                _sprinklerVisual.gameObject.SetActive(CurrentTool == Sprinkler && Sprinkler.InHand > 0);
            }
        }

        private ToolContext BuildContext()
        {
            // The body only yaws; pitch lives on the camera rig. Aimed tools
            // (hose) need the real view direction, so the look ray follows the
            // rendered camera. PlayerForward stays body-forward (horizontal)
            // for deck/cart tools (mower, liner).
            if (_camera == null)
            {
                _camera = Camera.main;
            }
            Ray lookRay = _camera != null
                ? new Ray(_camera.transform.position, _camera.transform.forward)
                : new Ray(transform.position + Vector3.up * 1.65f, transform.forward);
            return new ToolContext(
                transform.position, transform.forward, lookRay,
                _pitch.Grid, _bridge.EnqueueStampAction);
        }

        /// <summary>
        /// Mower model from the tool definition (TDD §5.3 "model prefab"). The
        /// prefab root sits on the cut anchor, mowForwardOffsetM ahead, same
        /// spot as the old placeholder; the model's own offset (handle in view,
        /// ART_DIRECTION §4) lives inside the prefab, so cut logic never moves.
        /// Visual only: the prefab carries no colliders (it would block the
        /// player's own CharacterController).
        /// </summary>
        private Transform BuildMowerVisual()
        {
            ToolDefinitionSO definition = Mower.Definition;
            GameObject prefab = ToolVisualResolver.Resolve(definition.modelPrefab, _baseMowerPrefab);
            if (prefab == null)
            {
                return BuildPlaceholderMowerVisual();
            }
            return InstantiateVisual(prefab, "MowerVisual", new Vector3(0f, 0f, definition.mowForwardOffsetM));
        }

        /// <summary>Liner cart: model from the definition (M.5b field), else the primitive placeholder.</summary>
        private Transform BuildLinerVisual()
        {
            GameObject prefab = ToolVisualResolver.Resolve(Liner.LinerDefinition.modelPrefab, _baseLinerPrefab);
            return prefab == null
                ? BuildPlaceholderLinerVisual()
                : InstantiateVisual(prefab, "LinerVisual", new Vector3(0f, 0f, Liner.LinerDefinition.forwardOffsetM));
        }

        /// <summary>Hose nozzle: model from the definition (M.5b field), else the primitive placeholder.</summary>
        private Transform BuildHoseVisual()
        {
            GameObject prefab = ToolVisualResolver.Resolve(Hose.HoseDefinition.modelPrefab, _baseHosePrefab);
            return WithoutShadow(prefab == null
                ? BuildPlaceholderHoseVisual()
                : InstantiateVisual(prefab, "HoseVisual", new Vector3(0.25f, 1.2f, 0.4f)));
        }

        /// <summary>
        /// Hand-held tools cast no shadow (M.10c): the player has no body, so
        /// the lone handle read as a floating capsule on the grass.
        /// </summary>
        private static Transform WithoutShadow(Transform visual)
        {
            foreach (Renderer part in visual.GetComponentsInChildren<Renderer>(true))
            {
                part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return visual;
        }

        /// <summary>
        /// Divot fork (M.6): model from the definition, else the primitive
        /// placeholder (ASSET_LIST #7 pending). The prefab root is the tine
        /// tips, so the same transform can be planted at the aim point.
        /// </summary>
        private Transform BuildRepairVisual()
        {
            GameObject prefab = Repair.RepairDefinition.modelPrefab;
            Transform visual = WithoutShadow(prefab == null
                ? BuildPlaceholderRepairVisual()
                : InstantiateVisual(prefab, "RepairVisual", _forkHandLocalPosition));
            visual.localRotation = Quaternion.Euler(_forkHandTiltDeg, 0f, 0f);
            return visual;
        }

        /// <summary>Sprinkler carried low in front; null without a kit.</summary>
        private Transform BuildSprinklerVisual() =>
            Sprinkler.Owned && Sprinkler.Kit.modelPrefab != null
                ? WithoutShadow(InstantiateVisual(Sprinkler.Kit.modelPrefab, "SprinklerVisual", new Vector3(0.46f, 0.72f, 0.85f)))
                : null;

        /// <summary>
        /// Fork placement (visual only): in hand while idle; while the trigger
        /// is held with a valid aim the tines stand on the aim point and poke
        /// into the ground.
        /// </summary>
        private void UpdateForkVisual()
        {
            ForkStruckThisFrame = false;
            bool poking = Repair.IsRepairing && (Repair.RepairedThisFrame || Repair.SmoothedRepairRate01 > 0.1f);
            if (poking)
            {
                float previous = _forkPokeTime;
                _forkPokeTime += Time.deltaTime;
                ForkStruckThisFrame = ForkPokeAnimation.CrossedStrike(previous, _forkPokeTime, _forkPokePeriodSeconds);
            }
            else
            {
                _forkPokeTime = 0f; // the next poke starts with a fresh wind-up
            }
            if (_repairVisual == null)
            {
                return;
            }

            if (Repair.IsRepairing)
            {
                float phase = _forkPokeTime / Mathf.Max(_forkPokePeriodSeconds, 0.05f);
                ForkPokeAnimation.Evaluate(phase, _forkPokeDepthM, _forkPokeLiftM, _forkPokeRecoilM,
                    out float offsetY, out float tiltDeg);
                _repairVisual.position = Repair.AimPoint + Vector3.up * offsetY;
                Vector3 toPlayer = transform.position - Repair.AimPoint;
                toPlayer.y = 0f;
                _repairVisual.rotation = toPlayer.sqrMagnitude > 1e-4f
                    ? Quaternion.LookRotation(-toPlayer.normalized, Vector3.up) * Quaternion.Euler(-15f + tiltDeg, 0f, 0f)
                    : transform.rotation;
            }
            else
            {
                _repairVisual.localPosition = _forkHandLocalPosition;
                _repairVisual.localRotation = Quaternion.Euler(_forkHandTiltDeg, 0f, 0f);
            }
        }

        private Transform InstantiateVisual(GameObject prefab, string name, Vector3 localPosition)
        {
            GameObject instance = Instantiate(prefab, transform, false);
            instance.name = name;
            instance.transform.localPosition = localPosition;
            instance.transform.localRotation = Quaternion.identity;
            return instance.transform;
        }

        /// <summary>
        /// Crude primitive push mower — fallback when the definition has no
        /// model prefab (scenes/tests without art).
        /// </summary>
        private Transform BuildPlaceholderMowerVisual()
        {
            var root = new GameObject("MowerVisual_Placeholder").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0f, 0f, Mower.Definition.mowForwardOffsetM);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(body.GetComponent<Collider>());
            body.name = "Body";
            body.transform.SetParent(root, false);
            body.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            body.transform.localScale = new Vector3(Mower.Definition.mowWidthM, 0.25f, 0.45f);

            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(handle.GetComponent<Collider>());
            handle.name = "Handle";
            handle.transform.SetParent(root, false);
            handle.transform.localPosition = new Vector3(0f, 0.6f, -0.35f);
            handle.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
            handle.transform.localScale = new Vector3(0.05f, 0.45f, 0.05f);

            return root;
        }

        /// <summary>Slim primitive liner cart (placeholder, like the mower).</summary>
        private Transform BuildPlaceholderLinerVisual()
        {
            var root = new GameObject("LinerVisual_Placeholder").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0f, 0f, Liner.LinerDefinition.forwardOffsetM);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(body.GetComponent<Collider>());
            body.name = "PaintBox";
            body.transform.SetParent(root, false);
            body.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            body.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f);

            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(handle.GetComponent<Collider>());
            handle.name = "Handle";
            handle.transform.SetParent(root, false);
            handle.transform.localPosition = new Vector3(0f, 0.6f, -0.35f);
            handle.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
            handle.transform.localScale = new Vector3(0.05f, 0.45f, 0.05f);

            return root;
        }

        /// <summary>
        /// Primitive divot fork: a handle and two tines; the root sits at the
        /// tine tips (TDD §4.5 placeholder until the Tripo model, ASSET_LIST #7).
        /// </summary>
        private Transform BuildPlaceholderRepairVisual()
        {
            var root = new GameObject("RepairVisual_Placeholder").transform;
            root.SetParent(transform, false);
            root.localPosition = _forkHandLocalPosition;
            root.localRotation = Quaternion.Euler(_forkHandTiltDeg, 0f, 0f);

            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(handle.GetComponent<Collider>());
            handle.name = "Handle";
            handle.transform.SetParent(root, false);
            handle.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            handle.transform.localScale = new Vector3(0.03f, 0.35f, 0.03f);

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(head.GetComponent<Collider>());
            head.name = "Head";
            head.transform.SetParent(root, false);
            head.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            head.transform.localScale = new Vector3(0.07f, 0.02f, 0.02f);

            for (int i = 0; i < 2; i++)
            {
                GameObject tine = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(tine.GetComponent<Collider>());
                tine.name = "Tine" + i;
                tine.transform.SetParent(root, false);
                tine.transform.localPosition = new Vector3(i == 0 ? -0.025f : 0.025f, 0.07f, 0f);
                tine.transform.localScale = new Vector3(0.008f, 0.14f, 0.008f);
            }
            return root;
        }

        /// <summary>Held-hose nozzle placeholder, just to the lower-right of view.</summary>
        private Transform BuildPlaceholderHoseVisual()
        {
            var root = new GameObject("HoseVisual_Placeholder").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0.25f, 1.2f, 0.4f);

            GameObject nozzle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(nozzle.GetComponent<Collider>());
            nozzle.name = "Nozzle";
            nozzle.transform.SetParent(root, false);
            nozzle.transform.localRotation = Quaternion.Euler(75f, 0f, 0f);
            nozzle.transform.localScale = new Vector3(0.04f, 0.2f, 0.04f);

            return root;
        }
    }
}
