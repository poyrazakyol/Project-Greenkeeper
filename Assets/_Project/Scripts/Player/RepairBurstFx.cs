using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Small soil + grass burst at the aim point when the fork finishes a spot
    /// (M.6 polish; same moment as the "done" tick). One world-space particle
    /// system is built once and reused for every burst via Emit — no
    /// per-burst instantiation, overlapping bursts are fine. The material is
    /// a scene-referenced asset so its shader ships in builds.
    /// </summary>
    [RequireComponent(typeof(ToolController))]
    public sealed class RepairBurstFx : MonoBehaviour
    {
        [SerializeField] private Material _particleMaterial;
        [SerializeField] private int _particlesPerBurst = 22;
        [SerializeField] private Color _soilColor = new Color(0.36f, 0.25f, 0.15f);
        [SerializeField] private Color _grassColor = new Color(0.38f, 0.58f, 0.22f);

        private ToolController _toolController;
        private ParticleSystem _particles;

        /// <summary>0–1 from VisualOptions.WorkEffects (M.10b).</summary>
        public float Amount { get; set; } = 1f;

        /// <summary>Bursts emitted so far (verification drivers).</summary>
        public int BurstCount { get; private set; }

        private void Awake()
        {
            _toolController = GetComponent<ToolController>();
        }

        private void Start()
        {
            _particles = BuildSystem();
        }

        private void LateUpdate()
        {
            if (_particles == null || !_toolController.RepairActive)
            {
                return;
            }
            var fork = _toolController.Repair;
            if (fork != null && fork.AimCellCompletedThisFrame)
            {
                Burst(fork.AimPoint);
            }
        }

        /// <summary>Emits one burst at a world position.</summary>
        public void Burst(Vector3 position)
        {
            int count = Mathf.RoundToInt(_particlesPerBurst * Amount);
            if (_particles == null || count == 0)
            {
                return;
            }
            var emit = new ParticleSystem.EmitParams
            {
                position = position + Vector3.up * 0.02f,
                applyShapeToPosition = true,
            };
            _particles.Emit(emit, count);
            BurstCount++;
        }

        private ParticleSystem BuildSystem()
        {
            var go = new GameObject("RepairBurst_Particles");
            // Not parented to the player: world-space bursts stay where the spot was.
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(_soilColor, _grassColor);
            main.gravityModifier = 1.2f; // ~0.2 m pop, ~0.4 s aloft, then the turf hides them
            main.maxParticles = 256;

            var emission = ps.emission;
            emission.enabled = false; // bursts only, via Emit

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 40f;
            shape.radius = 0.08f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // cone opens upwards

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0.2f)));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (_particleMaterial != null)
            {
                renderer.sharedMaterial = _particleMaterial;
            }
            return ps;
        }
    }
}
