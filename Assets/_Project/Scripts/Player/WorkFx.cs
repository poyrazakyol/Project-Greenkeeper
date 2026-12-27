using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Particles and wet paint of the tools at work (M.10b). Each effect is
    /// driven by what the tool really does: clippings by the grass that enters
    /// the basket, water by the spray, wet paint by a rolling cart. Systems are built
    /// once and fed through Emit, no per-frame instantiation. Reads the tools,
    /// never writes the grid.
    /// </summary>
    [RequireComponent(typeof(ToolController))]
    public sealed class WorkFx : MonoBehaviour
    {
        private static readonly int WetPaintId = Shader.PropertyToID("_GkWetPaint");

        [SerializeField] private WorkFxSettingsSO _settings;
        [SerializeField] private Material _clippingMaterial;
        [SerializeField] private Material _waterMaterial;
        [Tooltip("Scene object, wired on the instance.")]
        [SerializeField] private PitchRenderBridge _bridge;

        private ToolController _tools;
        private CharacterController _body;
        private Camera _camera;
        private ParticleSystem _clippings;
        private Mesh _leafMesh;
        private ParticleSystem _drops;
        private ParticleSystem _mist;
        private float _clippingDebt;
        private float _dropDebt;
        private float _mistDebt;
        private Vector3 _lastWetPosition;
        private bool _painting;

        /// <summary>0–1 from VisualOptions.WorkEffects; 0 emits nothing.</summary>
        public float Amount { get; set; } = 1f;

        /// <summary>Cutting load 0–1 (clippings, engine sound); 0 over mown grass.</summary>
        public float CutLoad01 => _cutLoad.Load01;
        private readonly CutLoadMeter _cutLoad = new CutLoadMeter();

        /// <summary>Emitted so far (verification drivers).</summary>
        public int ClippingsEmitted { get; private set; }
        public int DropsEmitted { get; private set; }
        public int WetStamps { get; private set; }

        private void Awake()
        {
            _tools = GetComponent<ToolController>();
            _body = GetComponent<CharacterController>();
        }

        private void Start()
        {
            if (_settings == null)
            {
                Debug.LogWarning("[WorkFx] No settings asset; work effects stay off.");
                enabled = false;
                return;
            }
            _clippings = BuildSystem("WorkFx_Clippings", _clippingMaterial, 400, _settings.clippingGravity, 1f, 1f);
            ShapeAsLeaves(_clippings);
            _drops = BuildSystem("WorkFx_Drops", _waterMaterial, 500, 1f, 0.022f, 0.045f);
            ParticleSystemRenderer dropRenderer = _drops.GetComponent<ParticleSystemRenderer>();
            dropRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            dropRenderer.velocityScale = 0.022f;
            dropRenderer.lengthScale = 1f;
            _mist = BuildSystem("WorkFx_Mist", _waterMaterial, 60, -0.01f, 0.5f, 1.1f);
            var fade = _mist.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
        }

        /// <summary>Single entry point of the options (LookController.ApplyOptions).</summary>
        public void ApplyAmounts(float effects01, float sounds01)
        {
            Amount = Mathf.Clamp01(effects01);
            float sounds = Mathf.Clamp01(sounds01);
            if (TryGetComponent(out RepairBurstFx burst))
            {
                burst.Amount = Amount;
            }
            if (TryGetComponent(out MowerAudio mowerAudio))
            {
                mowerAudio.WorkAmount = sounds;
            }
            if (TryGetComponent(out RepairAudio repairAudio))
            {
                repairAudio.WorkAmount = sounds;
            }
        }

        private void OnDisable() => Shader.SetGlobalVector(WetPaintId, Vector4.zero);

        private void LateUpdate()
        {
            // Unlit particles: follow the daylight by hand, or they glow at dusk.
            Light sun = RenderSettings.sun;
            float light = sun != null ? Mathf.Clamp(0.35f + sun.intensity * 0.5f, 0.35f, 1f) : 1f;
            EmitClippings(light);
            EmitWater(light);
            StampWetPaint();
        }

        private void EmitClippings(float light)
        {
            MowerTool mower = _tools.Mower;
            float rate = mower == null ? 0f : _cutLoad.Tick(mower.BasketFillL,
                _tools.MowerActive && mower.IsEngaged, Time.deltaTime, _settings.fullLoadLitresPerSecond);
            if (rate <= _settings.clippingMinRate)
            {
                _clippingDebt = 0f;
                return;
            }
            int count = Take(ref _clippingDebt, rate * _settings.clippingsPerSecond);
            Vector3 deck = transform.position + transform.forward * mower.Definition.mowForwardOffsetM;
            Vector3 outlet = deck + transform.rotation * _settings.clippingOutlet;
            Vector3 carried = _body != null ? _body.velocity * _settings.clippingCarry : Vector3.zero;
            carried.y = 0f;
            for (int i = 0; i < count; i++)
            {
                float throwing = Random.Range(0.6f, 1.25f);
                Vector3 velocity = transform.right * (_settings.clippingThrow.x * throwing) +
                    Vector3.up * (_settings.clippingThrow.y * Random.Range(0.5f, 1.3f)) +
                    transform.forward * Random.Range(-0.5f, 0.3f) + carried;
                var emit = new ParticleSystem.EmitParams
                {
                    position = outlet + transform.forward * Random.Range(-0.16f, 0.16f),
                    velocity = velocity,
                    startLifetime = Random.Range(0.5f, 0.8f),
                    startSize3D = new Vector3(_settings.clippingWidthM * Random.Range(0.7f, 1.2f),
                        Random.Range(_settings.clippingLengthM.x, _settings.clippingLengthM.y), 0.03f),
                    rotation3D = Random.rotationUniform.eulerAngles,
                    startColor = Shade(Color.Lerp(_settings.clippingDark, _settings.clippingLight, Random.value), light),
                };
                _clippings.Emit(emit, 1);
            }
            ClippingsEmitted += count;
        }

        private void EmitWater(float light)
        {
            HoseTool hose = _tools.Hose;
            if (!_tools.HoseActive || hose == null || !hose.IsSpraying || !TryAim(hose, out Vector3 landing))
            {
                _dropDebt = 0f;
                _mistDebt = 0f;
                return;
            }
            float[] steps = hose.HoseDefinition.pressureStepsLPerSec;
            float pressure = Mathf.Clamp01(hose.CurrentFlowLPerSec / Mathf.Max(steps[steps.Length - 1], 0.01f));
            Vector3 nozzle = _tools.HoseNozzle;
            float flight = _settings.dropFlightSeconds;
            float radius = hose.HoseDefinition.coneRadiusM;
            int drops = Take(ref _dropDebt, Mathf.Lerp(0.35f, 1f, pressure) * _settings.dropsPerSecond);
            for (int i = 0; i < drops; i++)
            {
                Vector2 offset = Random.insideUnitCircle * (radius * _settings.dropSpread);
                Vector3 target = landing + new Vector3(offset.x, 0f, offset.y);
                float t = flight * Random.Range(0.9f, 1.15f);
                var emit = new ParticleSystem.EmitParams
                {
                    position = nozzle,
                    // Ballistic: lands on the target exactly when its life ends.
                    velocity = (target - nozzle) / t - Physics.gravity * (0.5f * t),
                    startLifetime = t,
                    startColor = Shade(_settings.dropColor, light),
                };
                _drops.Emit(emit, 1);
            }
            DropsEmitted += drops;

            int mist = Take(ref _mistDebt, pressure * _settings.mistPerSecond);
            for (int i = 0; i < mist; i++)
            {
                Vector2 offset = Random.insideUnitCircle * (radius * 0.6f);
                var emit = new ParticleSystem.EmitParams
                {
                    position = landing + new Vector3(offset.x, 0.15f, offset.y),
                    velocity = new Vector3(0.18f, 0.22f, 0.12f),
                    startLifetime = Random.Range(0.8f, 1.4f),
                    startColor = Shade(_settings.mistColor, light),
                };
                _mist.Emit(emit, 1);
            }
        }

        /// <summary>
        /// Fresh paint shines: the time of painting goes into the bridge's own
        /// wet-paint texture; RT_Paint, the strokes and the save stay untouched.
        /// </summary>
        private void StampWetPaint()
        {
            Shader.SetGlobalVector(WetPaintId, new Vector4(
                Time.time + PitchRenderBridge.WetTimeOffset, 1f / _settings.wetPaintSeconds, _settings.wetPaintStrength * Amount, 0f));
            LinerTool liner = _tools.Liner;
            if (_bridge == null || liner == null || !_tools.LinerActive || !liner.IsPainting)
            {
                _painting = false;
                return;
            }
            Vector3 cart = transform.position + transform.forward * liner.LinerDefinition.forwardOffsetM;
            float minMove = _settings.wetPaintMinMoveM;
            if (!_painting)
            {
                _painting = true;
                _lastWetPosition = cart;
                return;
            }
            if (Amount <= 0f || (cart - _lastWetPosition).sqrMagnitude < minMove * minMove)
            {
                return;
            }
            _lastWetPosition = cart;
            // Slightly wider than the line, so its edge is wet too.
            _bridge.StampWetPaint(cart, liner.LinerDefinition.lineWidthM * 0.65f, Time.time);
            WetStamps++;
        }

        private bool TryAim(HoseTool hose, out Vector3 landing)
        {
            if (_camera == null)
            {
                _camera = Camera.main;
            }
            landing = default;
            return _camera != null && RepairTool.TryGroundHit(
                new Ray(_camera.transform.position, _camera.transform.forward), hose.HoseDefinition.maxRangeM, out landing);
        }

        private int Take(ref float debt, float perSecond)
        {
            debt += perSecond * Amount * Mathf.Min(Time.deltaTime, 0.05f);
            int count = (int)debt;
            debt -= count;
            return count;
        }

        /// <summary>Clippings are cut leaves: narrow bent strips that tumble in the air.</summary>
        private void ShapeAsLeaves(ParticleSystem ps)
        {
            var main = ps.main;
            main.startSize3D = true;
            main.startRotation3D = true;
            float spin = _settings.clippingSpinDeg * Mathf.Deg2Rad;
            var tumble = ps.rotationOverLifetime;
            tumble.enabled = true;
            tumble.separateAxes = true;
            tumble.x = tumble.y = tumble.z = new ParticleSystem.MinMaxCurve(-spin, spin);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.enableGPUInstancing = false; // a few hundred tiny strips batch on the CPU
            _leafMesh = BuildLeafMesh();
            renderer.mesh = _leafMesh;
        }

        /// <summary>
        /// Leaf of unit width (x) and length (y), bent in z, pointed at the tip,
        /// paler at the cut end. Both sides, as the particle material culls.
        /// </summary>
        public static Mesh BuildLeafMesh()
        {
            var vertices = new Vector3[7];
            var colors = new Color32[7];
            for (int row = 0; row < 3; row++)
            {
                float t = row / 3f;
                float half = 0.5f * (1f - 0.25f * t);
                float bend = Mathf.Sin(t * Mathf.PI) * 0.5f;
                float tone = Mathf.Lerp(1f, 0.82f, t);
                vertices[row * 2] = new Vector3(-half, t - 0.5f, bend);
                vertices[row * 2 + 1] = new Vector3(half, t - 0.5f, bend);
                colors[row * 2] = colors[row * 2 + 1] = new Color(tone, tone, tone, 1f);
            }
            vertices[6] = new Vector3(0f, 0.5f, 0f);
            colors[6] = new Color(0.82f, 0.82f, 0.82f, 1f);
            var mesh = new Mesh { name = "WorkFx_Leaf", hideFlags = HideFlags.DontSave };
            mesh.vertices = vertices;
            // Byte colours: particle meshes misread float ones (black and orange ends).
            mesh.colors32 = colors;
            mesh.triangles = new[]
            {
                0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5, 4, 6, 5,
                0, 1, 2, 1, 3, 2, 2, 3, 4, 3, 5, 4, 4, 5, 6
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            if (_leafMesh != null)
            {
                Destroy(_leafMesh);
            }
        }

        private static Color Shade(Color c, float light) => new Color(c.r * light, c.g * light, c.b * light, c.a);

        private static ParticleSystem BuildSystem(string systemName, Material material, int max, float gravity,
            float minSize, float maxSize)
        {
            // Not parented to the player: what was thrown stays in the world.
            var go = new GameObject(systemName);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = gravity;
            main.maxParticles = max;
            var emission = ps.emission;
            emission.enabled = false; // only via Emit
            var shape = ps.shape;
            shape.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }
            return ps;
        }
    }
}
