using UnityEngine;
using UnityEngine.Audio;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Falling rain around the camera (M.10d): one box of streaks above the
    /// viewer and small splashes on the ground, both built in code. Visual
    /// only; the moisture follows the day plan. <see cref="LookController"/>
    /// sets the amounts.
    /// </summary>
    public sealed class RainFx : MonoBehaviour
    {
        [SerializeField] private Material _material;
        [Header("Streaks")]
        [SerializeField, Min(0f)] private float _dropsPerSecond = 2200f;
        [SerializeField, Min(1f)] private float _areaM = 26f;
        [SerializeField, Min(1f)] private float _heightM = 8f;
        [SerializeField, Min(1f)] private float _fallSpeed = 11f;
        [Tooltip("Lean of the falling rain.")]
        [SerializeField, Range(0f, 30f)] private float _tiltDeg = 6f;
        [SerializeField] private Color _dropColor = new Color(0.95f, 0.98f, 1f, 0.5f);
        [Header("Splashes")]
        [SerializeField, Min(0f)] private float _splashesPerSecond = 500f;
        [SerializeField, Min(1f)] private float _splashAreaM = 14f;
        [SerializeField] private Color _splashColor = new Color(0.85f, 0.9f, 0.95f, 0.45f);

        [Header("Sound slot (no clip = silent)")]
        [SerializeField] private AudioClip _loopClip;
        [SerializeField] private AudioMixerGroup _output;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.55f;

        private SoundLoop _sound;
        private ParticleSystem _drops;
        private ParticleSystem _splashes;
        private Transform _camera;

        /// <summary>Rain falling, 0-1 (weather and time of day).</summary>
        public float Amount { get; set; }
        /// <summary>Share of the particles (effects setting).</summary>
        public float Density { get; set; } = 1f;
        public int DropsAlive => _drops != null ? _drops.particleCount : 0;

        private void Awake() => _sound = new SoundLoop(gameObject, _loopClip, _output, _volume);

        private void LateUpdate()
        {
            _sound.Set(Amount);
            float amount = Amount * Density;
            if (amount <= 0.001f && _drops == null)
            {
                return; // dry days build nothing
            }
            if (_camera == null)
            {
                Camera main = Camera.main;
                if (main == null)
                {
                    return;
                }
                _camera = main.transform;
            }
            if (_drops == null)
            {
                Build();
            }
            Light sun = RenderSettings.sun;
            float light = Mathf.Clamp(RenderSettings.ambientSkyColor.grayscale + (sun != null ? sun.intensity * 0.15f : 0f) + 0.25f, 0.4f, 1f);
            // More of the box lies where the viewer looks.
            Vector3 ahead = Vector3.ProjectOnPlane(_camera.forward, Vector3.up).normalized * (_areaM * 0.25f);
            Vector3 centre = _camera.position + ahead;
            _drops.transform.position = centre + Vector3.up * _heightM;
            _splashes.transform.position = new Vector3(centre.x, 0.03f, centre.z);
            Emit(_drops, _dropsPerSecond * amount, _dropColor, light);
            Emit(_splashes, _splashesPerSecond * amount, _splashColor, light);
        }

        private static void Emit(ParticleSystem ps, float rate, Color color, float light)
        {
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = rate;
            ParticleSystem.MainModule main = ps.main;
            main.startColor = new Color(color.r * light, color.g * light, color.b * light, color.a);
        }

        private void Build()
        {
            float life = (_heightM + 2f) / _fallSpeed;
            _drops = Create("Rain_Drops", _dropsPerSecond * life, new Vector3(_areaM, _areaM, 0.5f));
            _drops.transform.rotation = Quaternion.Euler(90f - _tiltDeg, 25f, 0f);
            ParticleSystem.MainModule main = _drops.main;
            main.startLifetime = life;
            main.startSpeed = new ParticleSystem.MinMaxCurve(_fallSpeed * 0.85f, _fallSpeed * 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.009f, 0.018f);
            var streaks = _drops.GetComponent<ParticleSystemRenderer>();
            streaks.renderMode = ParticleSystemRenderMode.Stretch;
            streaks.velocityScale = 0.045f;
            streaks.lengthScale = 1f;
            streaks.maxParticleSize = 0.004f; // a drop right in front of the eye stays thin

            _splashes = Create("Rain_Splashes", _splashesPerSecond * 0.2f, new Vector3(_splashAreaM, _splashAreaM, 0.01f));
            _splashes.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            main = _splashes.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.04f);

            _drops.Play();
            _splashes.Play();
        }

        private ParticleSystem Create(string systemName, float alive, Vector3 box)
        {
            var go = new GameObject(systemName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.CeilToInt(alive * 1.3f);
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }
    }
}
