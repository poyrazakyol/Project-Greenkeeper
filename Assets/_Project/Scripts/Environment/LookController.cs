using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Pitch;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Applies the <see cref="LookProfileSO"/> to the scene over the day
    /// (M.10a): sun, trilight ambient, sky, fog, colour grade and floodlight
    /// glow follow the OnDayStatus channel. Also the single place that applies
    /// <see cref="VisualOptions"/>. Works on instances of the sky material and
    /// the volume profile, so playing never modifies the assets. Visual only.
    /// </summary>
    public sealed class LookController : MonoBehaviour
    {
        private static readonly int SkyTopId = Shader.PropertyToID("_SkyTop");
        private static readonly int MirrorTopId = Shader.PropertyToID("_GkSkyTop");
        private static readonly int MirrorHorizonId = Shader.PropertyToID("_GkSkyHorizon");
        private static readonly int SkyHorizonId = Shader.PropertyToID("_SkyHorizon");
        private static readonly int HorizonFalloffId = Shader.PropertyToID("_HorizonFalloff");
        private static readonly int SunGlowId = Shader.PropertyToID("_SunGlow");
        private static readonly int CloudColorId = Shader.PropertyToID("_CloudColor");
        private static readonly int CloudCoverId = Shader.PropertyToID("_CloudCover");
        private static readonly int HillColorId = Shader.PropertyToID("_HillColor");
        private static readonly int SkyBrightnessId = Shader.PropertyToID("_SkyBrightness");
        private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");

        private static readonly int WindId = Shader.PropertyToID("_GkWind");

        /// <summary>A larger jump (new day, loaded save, debug) is shown at once instead of eased.</summary>
        private const float SnapDelta01 = 0.02f;
        /// <summary>The sky reflection on the props is refreshed once per this much day.</summary>
        private const float ReflectionStep01 = 0.02f;

        [SerializeField] private Light _sun;
        [SerializeField] private Material _skyMaterial;
        [SerializeField] private Volume _volume;
        [SerializeField] private LookProfileSO _profile;
        [SerializeField] private DayStatusEventChannelSO _dayStatusChannel;
        [SerializeField] private StadiumEnvironment _environment;
        [SerializeField] private GrassRenderer _grass;
        [Tooltip("Work effects on the player (M.10b).")]
        [SerializeField] private WorkFx _workFx;
        [Tooltip("SSAO feature of the renderer asset; its active state is restored on destroy.")]
        [SerializeField] private ScriptableRendererFeature _ambientOcclusion;
        [Tooltip("Seconds to ease between two day-status ticks.")]
        [SerializeField, Min(0.01f)] private float _smoothSeconds = 0.6f;

        private Material _sky;
        private VolumeProfile _post;
        private UniversalAdditionalLightData _sunData;
        private bool _ambientOcclusionWasActive;
        // Runtime copy of the pipeline asset: MSAA and render scale are asset
        // values, and playing must not edit the asset.
        private UniversalRenderPipelineAsset _pipeline;
        private RenderPipelineAsset _authoredPipeline;
        private int _authoredShadowMap;
        private int _authoredCascades;
        private float _targetTime01;
        private float _velocity;
        private float _reflectionTime01 = -1f;

        public float Time01 { get; private set; }
        /// <summary>Shadow map and cascades of the lowest shadow level.</summary>
        private const int LowShadowMap = 1024;
        private const int LowCascades = 2;

        public VisualOptions Options { get; private set; } = VisualOptions.Default;
        /// <summary>Debug: holds the light at this time of day; the clock itself is untouched. Null follows the day.</summary>
        public float? TimeOverride01 { get; set; }

        private void Awake()
        {
            if (_sun == null || _skyMaterial == null || _volume == null || _profile == null)
            {
                Debug.LogWarning("[LookController] Not wired; default lighting stays.");
                enabled = false;
                return;
            }
            _sky = new Material(_skyMaterial);
            _post = _volume.profile; // instantiates the shared profile
            _sunData = _sun.GetUniversalAdditionalLightData();
            _ambientOcclusionWasActive = _ambientOcclusion != null && _ambientOcclusion.isActive;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset current)
            {
                _authoredPipeline = QualitySettings.renderPipeline;
                _pipeline = Instantiate(current);
                _pipeline.name = current.name + " (runtime)";
                _authoredShadowMap = current.mainLightShadowmapResolution;
                _authoredCascades = current.shadowCascadeCount;
                QualitySettings.renderPipeline = _pipeline;
            }
            RenderSettings.skybox = _sky;
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            ApplyOptions(Options);
            Apply(0f);
        }

        private void OnEnable()
        {
            if (_dayStatusChannel != null)
            {
                _dayStatusChannel.Subscribe(HandleDayStatus);
            }
        }

        private void OnDisable()
        {
            if (_dayStatusChannel != null)
            {
                _dayStatusChannel.Unsubscribe(HandleDayStatus);
            }
        }

        private void HandleDayStatus(DayStatus status) => _targetTime01 = status.Time01;

        private void Update()
        {
            float target = TimeOverride01 ?? _targetTime01;
            if (Mathf.Approximately(target, Time01))
            {
                return;
            }
            if (Mathf.Abs(target - Time01) > SnapDelta01)
            {
                _velocity = 0f;
                Apply(target);
                return;
            }
            // Unscaled: the light keeps easing in while a menu pauses the clock.
            Apply(Mathf.SmoothDamp(Time01, target, ref _velocity, _smoothSeconds, Mathf.Infinity, Time.unscaledDeltaTime));
        }

        private void Apply(float time01)
        {
            Time01 = Mathf.Clamp01(time01);
            LookKey key = _profile.Evaluate(Time01);

            _sun.transform.rotation = Quaternion.Euler(key.sunElevationDeg, key.sunAzimuthDeg + 180f, 0f);
            _sun.color = key.sunColor;
            _sun.intensity = key.sunIntensity;
            _sun.shadowStrength = key.shadowStrength;

            RenderSettings.ambientSkyColor = key.ambientSky;
            RenderSettings.ambientEquatorColor = key.ambientEquator;
            RenderSettings.ambientGroundColor = key.ambientGround;
            // The fog and the sky below the horizon must meet in one colour.
            RenderSettings.fogColor = (key.fogColor.linear * key.skyBrightness).gamma;
            RenderSettings.fogDensity = key.fogDensity;

            _sky.SetFloat(SkyBrightnessId, key.skyBrightness);
            _sky.SetColor(SkyTopId, key.skyTop);
            _sky.SetColor(SkyHorizonId, key.skyHorizon);
            // Standing water mirrors the same sky (PitchGround).
            Shader.SetGlobalVector(MirrorTopId, key.skyTop.linear * key.skyBrightness);
            Shader.SetGlobalVector(MirrorHorizonId, key.skyHorizon.linear * key.skyBrightness);
            _sky.SetFloat(HorizonFalloffId, key.horizonFalloff);
            _sky.SetColor(SunGlowId, key.sunGlow);
            _sky.SetColor(CloudColorId, key.cloudColor);
            _sky.SetFloat(CloudCoverId, key.cloudCover);
            _sky.SetColor(HillColorId, key.hillColor);
            _sky.SetColor(GroundColorId, key.fogColor);

            ApplyGrade(key);
            if (_environment != null)
            {
                _environment.SetFloodlights(key.floodlights * _profile.floodlightEmission);
            }
            if (Mathf.Abs(Time01 - _reflectionTime01) >= ReflectionStep01)
            {
                _reflectionTime01 = Time01;
                DynamicGI.UpdateEnvironment();
            }
        }

        private void ApplyGrade(in LookKey key)
        {
            if (_post.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(key.exposureEv + Options.BrightnessEv);
                color.contrast.Override(key.contrast);
                color.saturation.Override(key.saturation);
            }
            if (_post.TryGet(out WhiteBalance balance))
            {
                balance.temperature.Override(key.temperature);
            }
            if (_post.TryGet(out Bloom bloom))
            {
                bloom.intensity.Override(key.bloomIntensity);
                bloom.threshold.Override(_profile.bloomThreshold);
                bloom.scatter.Override(_profile.bloomScatter);
            }
            if (_post.TryGet(out Vignette vignette))
            {
                vignette.intensity.Override(key.vignette);
            }
        }

        /// <summary>Switches effects on/off; the settings menu (M.10c) and the debug panel call this.</summary>
        public void ApplyOptions(VisualOptions options)
        {
            Options = options;
            if (_sky == null)
            {
                return; // not awake yet; Awake applies Options
            }
            // Per light, not on the pipeline asset: playing must not edit assets.
            _sun.shadows = options.Shadows == ShadowQualityLevel.Off ? LightShadows.None
                : options.Shadows == ShadowQualityLevel.Hard ? LightShadows.Hard : LightShadows.Soft;
            _sunData.softShadowQuality = options.Shadows == ShadowQualityLevel.SoftHigh
                ? SoftShadowQuality.High : SoftShadowQuality.Low;
            if (_pipeline != null)
            {
                bool low = options.Shadows == ShadowQualityLevel.Hard;
                _pipeline.msaaSampleCount = options.AntiAliasing;
                _pipeline.renderScale = options.RenderScale;
                _pipeline.mainLightShadowmapResolution = low ? Mathf.Min(LowShadowMap, _authoredShadowMap) : _authoredShadowMap;
                _pipeline.shadowCascadeCount = low ? Mathf.Min(LowCascades, _authoredCascades) : _authoredCascades;
            }
            if (_grass != null)
            {
                _grass.DensityScale = options.GrassDensity;
            }
            Shader.SetGlobalFloat(WindId, Mathf.Clamp01(options.Wind));
            if (_workFx != null)
            {
                _workFx.ApplyAmounts(options.WorkEffects, options.WorkSounds);
            }
            if (_ambientOcclusion != null)
            {
                _ambientOcclusion.SetActive(options.AmbientOcclusion);
            }
            if (_post.TryGet(out Bloom bloom))
            {
                bloom.active = options.Bloom;
            }
            if (_post.TryGet(out Vignette vignette))
            {
                vignette.active = options.Vignette;
            }
            ApplyGrade(_profile.Evaluate(Time01)); // brightness
        }

        private void OnDestroy()
        {
            if (_sky != null)
            {
                Destroy(_sky);
                if (_ambientOcclusion != null)
                {
                    _ambientOcclusion.SetActive(_ambientOcclusionWasActive);
                }
                if (_pipeline != null)
                {
                    QualitySettings.renderPipeline = _authoredPipeline;
                    Destroy(_pipeline);
                }
            }
        }
    }
}
