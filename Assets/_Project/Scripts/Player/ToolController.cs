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
    /// wheel + OnToolChanged channel arrive at M.9. Scene references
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
        [Tooltip("Announces the equipped tool's line guidance strength (0 when it is not a liner) — M.3.5.")]
        [SerializeField] private FloatEventChannelSO _lineGuidanceChannel;
        [Tooltip("M.5b: shop purchases arrive here; the payload is the upgrade's tool definition.")]
        [SerializeField] private ToolUpgradeEventChannelSO _toolUpgradedChannel;

        public MowerTool Mower { get; private set; }
        public LinerTool Liner { get; private set; }
        public HoseTool Hose { get; private set; }
        public ITool CurrentTool { get; private set; }
        public bool MowerActive => CurrentTool == Mower;
        public bool HoseActive => CurrentTool == Hose;
        /// <summary>M.5b: walk/sprint multiplier of the equipped tool's definition (Pro equipment pushes easier).</summary>
        public float CurrentMoveSpeedMultiplier =>
            CurrentTool == Mower ? Mower.Definition.moveSpeedMultiplier
            : CurrentTool == Liner ? Liner.LinerDefinition.moveSpeedMultiplier
            : Hose.HoseDefinition.moveSpeedMultiplier;
        public string CurrentToolName =>
            CurrentTool == Mower ? "Mower" : CurrentTool == Liner ? "Liner" : "Hose";

        private PlayerInputProvider _input;
        private ITool[] _tools;
        private int _currentIndex;
        private Transform _mowerVisual;
        private Transform _linerVisual;
        private Transform _hoseVisual;
        private Camera _camera;
        // Base models (M.5b): an upgrade without its own model keeps these.
        private GameObject _baseMowerPrefab;
        private GameObject _baseLinerPrefab;
        private GameObject _baseHosePrefab;

        private void Awake()
        {
            _input = GetComponent<PlayerInputProvider>();
            // Constructed in Awake (needs only the SOs) so sibling components
            // (MowerAudio, CameraFeel) can rely on the tools being non-null in
            // their Start — Unity runs all Awakes before any Start, while the
            // order of Starts on one GameObject is undefined.
            Mower = new MowerTool(_mowerDefinition);
            Liner = new LinerTool(_linerDefinition);
            Hose = new HoseTool(_hoseDefinition);
            _tools = new ITool[] { Mower, Liner, Hose };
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
        }

        private void OnDisable()
        {
            if (_toolUpgradedChannel != null)
            {
                _toolUpgradedChannel.Unsubscribe(OnToolUpgraded);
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
            switch (upgrade)
            {
                case ToolDefinitionSO mower:
                    Mower.SetDefinition(mower);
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
                default:
                    Debug.LogWarning("[ToolController] Unknown upgrade type: " + (upgrade != null ? upgrade.GetType().Name : "null"));
                    return;
            }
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

        private void Start()
        {
            // Equip stays in Start: the context touches scene-wired Pitch
            // components whose own Awakes must have run.
            _mowerVisual = BuildMowerVisual();
            _linerVisual = BuildLinerVisual();
            _hoseVisual = BuildHoseVisual();
            CurrentTool.OnEquip(BuildContext());
            ApplyVisualForCurrentTool();
            RaiseLineGuidance();
        }

        private void Update()
        {
            ToolContext ctx = BuildContext();

            if (_input.ToolWheel.WasPressedThisFrame())
            {
                CycleTool(ctx);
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

            if (_input.Interact.IsPressed())
            {
                Mower.TickEmptyHold(Time.deltaTime);
            }
            else if (_input.Interact.WasReleasedThisFrame())
            {
                Mower.ResetEmptyHold();
            }
        }

        private void CycleTool(in ToolContext ctx)
        {
            CurrentTool.OnUseReleased(ctx); // close any active stroke
            CurrentTool.OnUnequip();
            _currentIndex = (_currentIndex + 1) % _tools.Length;
            CurrentTool = _tools[_currentIndex];
            CurrentTool.OnEquip(ctx);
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
            return prefab == null
                ? BuildPlaceholderHoseVisual()
                : InstantiateVisual(prefab, "HoseVisual", new Vector3(0.25f, 1.2f, 0.4f));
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
