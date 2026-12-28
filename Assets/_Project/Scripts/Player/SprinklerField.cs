using System.Collections.Generic;
using Greenkeeper.Core;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using UnityEngine;
using UnityEngine.Audio;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Runs the placed sprinklers (TDD §4.4, M.10d): waters the grid on game
    /// time and shows the bodies with a turning head and two jets. The jets
    /// are picture only; the wet circle on the turf comes from the grid.
    /// </summary>
    public sealed class SprinklerField : MonoBehaviour
    {
        private const float JetAngleDeg = 35f;

        [SerializeField] private ToolController _tools;
        [SerializeField] private PitchController _pitch;
        [SerializeField] private TimeSystem _timeSystem;
        [SerializeField] private WorkFx _workFx;
        [SerializeField] private Material _waterMaterial;
        [SerializeField, Min(0f)] private float _headDegPerSecond = 55f;
        [Tooltip("Drops per second and jet at full effects.")]
        [SerializeField, Min(0f)] private float _dropsPerSecond = 160f;

        [Header("Sound slot (no clip = silent)")]
        [SerializeField] private AudioClip _loopClip;
        [SerializeField] private AudioMixerGroup _output;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.45f;
        [SerializeField, Min(1f)] private float _hearingM = 28f;

        private sealed class View
        {
            public SoundLoop Sound;
            public Transform Root;
            public Transform Head;
            public ParticleSystem[] Jets;
        }

        private readonly List<View> _views = new List<View>();
        private int _version = -1;

        public int Shown => _views.Count;

        private void Update()
        {
            SprinklerTool tool = _tools.Sprinkler;
            if (tool == null || _pitch.Grid == null)
            {
                return;
            }
            float gameSeconds = _timeSystem.ScaledDeltaTime;
            tool.Set.Water(_pitch.Grid, tool.Kit, gameSeconds);
            if (_version != tool.Set.Version)
            {
                _version = tool.Set.Version;
                Rebuild(tool);
            }
            if (_views.Count == 0)
            {
                return;
            }
            bool running = gameSeconds > 0f;
            Light sun = RenderSettings.sun;
            float light = sun != null ? Mathf.Clamp(0.35f + sun.intensity * 0.5f, 0.35f, 1f) : 1f;
            foreach (View view in _views)
            {
                view.Sound.Set(running ? 1f : 0f);
                if (running)
                {
                    view.Head.Rotate(0f, _headDegPerSecond * Time.deltaTime, 0f, Space.World);
                }
                foreach (ParticleSystem jet in view.Jets)
                {
                    var emission = jet.emission;
                    emission.rateOverTime = running ? _dropsPerSecond * _workFx.Amount : 0f;
                    var main = jet.main;
                    main.startColor = new Color(0.82f * light, 0.9f * light, 0.95f * light, 0.8f);
                }
            }
        }

        private void Rebuild(SprinklerTool tool)
        {
            foreach (View view in _views)
            {
                Destroy(view.Root.gameObject);
            }
            _views.Clear();
            foreach (Vector2 at in tool.Set.Placed)
            {
                GameObject body = Instantiate(tool.Kit.modelPrefab, new Vector3(at.x, 0f, at.y),
                    Quaternion.Euler(0f, at.x * 57f, 0f), transform);
                Transform head = body.transform.Find("Head");
                if (head == null)
                {
                    head = new GameObject("Head").transform; // a one-piece model: only the jets turn
                    head.SetParent(body.transform, false);
                    head.localPosition = new Vector3(0f, 0.45f, 0f);
                }
                _views.Add(new View
                {
                    Root = body.transform, Head = head,
                    Sound = new SoundLoop(body, _loopClip, _output, _volume, _hearingM),
                    Jets = new[] { Jet(head, 0f, tool.Kit.radiusM), Jet(head, 180f, tool.Kit.radiusM * 0.6f) }
                });
            }
        }

        /// <summary>Drops that land spread between the sprinkler and the rim of its circle.</summary>
        private ParticleSystem Jet(Transform head, float yawDeg, float reachM)
        {
            var go = new GameObject("Jet");
            go.transform.SetParent(head, false);
            go.transform.localRotation = Quaternion.Euler(-JetAngleDeg, yawDeg, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            // Range of a throw: v² · sin(2a) / g.
            float speed = Mathf.Sqrt(reachM * 9.81f / Mathf.Sin(2f * JetAngleDeg * Mathf.Deg2Rad));
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
            main.startLifetime = 2f * speed * Mathf.Sin(JetAngleDeg * Mathf.Deg2Rad) / 9.81f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.1f);
            main.gravityModifier = 1f;
            main.maxParticles = 450;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 3f;
            shape.radius = 0.01f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _waterMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.03f;
            renderer.lengthScale = 1f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }
    }
}
