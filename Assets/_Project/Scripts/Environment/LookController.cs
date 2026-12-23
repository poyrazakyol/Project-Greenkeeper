using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Applies a <see cref="LookProfileSO"/> to the scene (M.10a): sun,
    /// trilight ambient, sky material, fog and the post-processing volume.
    /// Works on instances of the sky material and the volume profile, so
    /// playing never modifies the assets. Visual only.
    /// </summary>
    public sealed class LookController : MonoBehaviour
    {
        private static readonly int SkyTopId = Shader.PropertyToID("_SkyTop");
        private static readonly int SkyHorizonId = Shader.PropertyToID("_SkyHorizon");
        private static readonly int SunGlowId = Shader.PropertyToID("_SunGlow");
        private static readonly int CloudColorId = Shader.PropertyToID("_CloudColor");
        private static readonly int CloudCoverId = Shader.PropertyToID("_CloudCover");
        private static readonly int HillColorId = Shader.PropertyToID("_HillColor");
        private static readonly int SkyBrightnessId = Shader.PropertyToID("_SkyBrightness");
        private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");

        [SerializeField] private Light _sun;
        [SerializeField] private Material _skyMaterial;
        [SerializeField] private Volume _volume;
        [Tooltip("Index 0 is the game's look; the others are only reachable from the debug panel.")]
        [SerializeField] private LookProfileSO[] _profiles;

        private Material _sky;
        private VolumeProfile _post;

        public int ProfileCount => _profiles != null ? _profiles.Length : 0;
        public int ProfileIndex { get; private set; }
        public LookProfileSO Profile => ProfileCount > 0 ? _profiles[ProfileIndex] : null;
        public float Time01 { get; private set; }

        private void Awake()
        {
            if (_sun == null || _skyMaterial == null || _volume == null || ProfileCount == 0)
            {
                Debug.LogWarning("[LookController] Not wired; default lighting stays.");
                enabled = false;
                return;
            }
            _sky = new Material(_skyMaterial);
            _post = _volume.profile; // instantiates the shared profile
            RenderSettings.skybox = _sky;
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            Apply(0, 0f);
        }

        public void Apply(int profileIndex, float time01)
        {
            if (_sky == null)
            {
                return;
            }
            ProfileIndex = Mathf.Clamp(profileIndex, 0, ProfileCount - 1);
            Time01 = Mathf.Clamp01(time01);
            LookKey key = Profile.Evaluate(Time01);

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
            _sky.SetColor(SunGlowId, key.sunGlow);
            _sky.SetColor(CloudColorId, key.cloudColor);
            _sky.SetFloat(CloudCoverId, key.cloudCover);
            _sky.SetColor(HillColorId, key.hillColor);
            _sky.SetColor(GroundColorId, key.fogColor);

            ApplyGrade(Profile);
            DynamicGI.UpdateEnvironment(); // sky reflection for the Lit props
        }

        private void ApplyGrade(LookProfileSO p)
        {
            if (_post.TryGet(out Tonemapping tonemapping))
            {
                tonemapping.mode.Override(p.tonemap == LookTonemap.Aces ? TonemappingMode.ACES : TonemappingMode.Neutral);
            }
            if (_post.TryGet(out ColorAdjustments color))
            {
                color.postExposure.Override(p.exposureEv);
                color.contrast.Override(p.contrast);
                color.saturation.Override(p.saturation);
            }
            if (_post.TryGet(out WhiteBalance balance))
            {
                balance.temperature.Override(p.temperature);
                balance.tint.Override(p.tint);
            }
            if (_post.TryGet(out SplitToning split))
            {
                split.shadows.Override(p.splitShadows);
                split.highlights.Override(p.splitHighlights);
            }
            if (_post.TryGet(out Bloom bloom))
            {
                bloom.intensity.Override(p.bloomIntensity);
                bloom.threshold.Override(p.bloomThreshold);
                bloom.scatter.Override(p.bloomScatter);
            }
            if (_post.TryGet(out Vignette vignette))
            {
                vignette.intensity.Override(p.vignette);
            }
        }

        private void OnDestroy()
        {
            if (_sky != null)
            {
                Destroy(_sky);
            }
        }
    }
}
