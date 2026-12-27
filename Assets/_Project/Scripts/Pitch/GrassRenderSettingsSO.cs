using UnityEngine;

namespace Greenkeeper.Pitch
{
    /// <summary>
    /// Tuning data for the instanced grass renderer (TDD §3.3). All densities,
    /// distances and colors live here so T1 perf tuning never touches code
    /// (data-in-SO rule, TDD §1.2).
    /// </summary>
    [CreateAssetMenu(menuName = "Greenkeeper/Grass Render Settings", fileName = "GrassRender_New")]
    public sealed class GrassRenderSettingsSO : ScriptableObject
    {
        [Header("Tiling")]
        public float tileSizeM = 8f;
        [Tooltip("Hard cap per tile so a bad density value cannot explode the draw call.")]
        public int maxInstancesPerTile = 24000;

        [Header("LOD bands (distance from camera, meters)")]
        public float nearEndM = 18f;
        public float midEndM = 42f;
        public float farEndM = 70f;

        [Header("Density (blades per m²)")]
        public float nearDensityPerM2 = 500f;
        public float midDensityPerM2 = 130f;
        [Tooltip("Blade width multiplier reached at the mid band end; fewer blades stay visually dense.")]
        public float midWidthScale = 2.2f;

        [Header("Blade shape (meters)")]
        [Tooltip("World height of a blade when the RT height channel is at maximum (60 mm logical). Slight visual exaggeration over the logical value is intended.")]
        public float bladeHeightAtMaxM = 0.107f;
        public float bladeWidthM = 0.008f;
        [Range(0f, 0.5f)] public float bladeHeightJitter = 0.2f;
        [Range(0f, 0.5f)] public float bladeWidthJitter = 0.25f;

        [Header("Color (sampled health/moisture mapping)")]
        public Color healthyColor = new Color(0.20f, 0.50f, 0.14f);
        public Color dryColor = new Color(0.55f, 0.52f, 0.18f);
        [Tooltip("Multiplier applied at full moisture; wet grass reads darker and richer.")]
        [Range(0.5f, 1f)] public float moistureDarken = 0.85f;
        [Tooltip("Root-to-tip ambient occlusion: brightness multiplier at the blade root.")]
        [Range(0f, 1f)] public float rootDarken = 0.55f;

        [Header("Light response (M.10a, shared by blades, pitch ground and surroundings)")]
        [Tooltip("Multiplies the grass colour at the blade tip (warm, bright).")]
        public Vector3 tipTint = new Vector3(0.56f, 0.80f, 0.54f);
        [Tooltip("Multiplies the grass colour at the blade root and on the ground under it.")]
        public Vector3 rootTint = new Vector3(0.44f, 0.64f, 0.46f);
        [Tooltip("Brightness/hue difference between patches and between single blades.")]
        [Range(0f, 0.5f)] public float toneVariation = 0.12f;
        [Tooltip("Glow of the tips when looking toward the sun.")]
        [Range(0f, 2f)] public float translucency = 0.9f;
        [Tooltip("How far the sunlight wraps around a blade. Higher = flatter light.")]
        [Range(0f, 1f)] public float diffuseWrap = 0.25f;
        [Tooltip("Multiplies the colour of mown grass: short turf reads lighter than tall grass.")]
        public Vector3 mownTint = new Vector3(1.27f, 1.05f, 1.45f);
        [Tooltip("Full mown colour at or below this height (mm).")]
        public float mownTintFullMm = 32f;
        [Tooltip("No mown colour at or above this height (mm).")]
        public float mownTintZeroMm = 45f;
        [Tooltip("Exponent from grass height to blade length: above 1 a mown lawn looks shorter and tidier next to tall grass.")]
        [Range(1f, 3f)] public float bladeHeightCurve = 2.2f;
        [Tooltip("Top-down blade texture under short grass (built by GrassTextureBuilder; linear).")]
        public Texture2D groundDetailTexture;
        [Tooltip("Size of one tile of that texture (m).")]
        [Min(0.1f)] public float groundDetailTileM = 1.2f;
        [Tooltip("Brightness contrast of that texture.")]
        [Range(0f, 2f)] public float groundDetail = 1.25f;
        [Tooltip("How strongly it tilts the light.")]
        [Range(0f, 1f)] public float groundDetailNormal = 0.35f;

        [Header("Damage")]
        [Tooltip("RT damage channel value above which a blade is culled (bald spot).")]
        [Range(0f, 1f)] public float damageDiscardThreshold = 0.5f;

        [Header("Fresh turf (M.6 — turf re-laid by the divot fork, FreshTurfMap)")]
        [Tooltip("Light green of new turf.")]
        public Color freshTintColor = new Color(0.52f, 0.80f, 0.30f);
        [Tooltip("How far a new patch leans to that colour; the rest is the colour of the turf around it.")]
        [Range(0f, 1f)] public float freshTintStrength = 0.2f;
        [Tooltip("Regrowth nights left at which a patch looks brand new; it blends in as the counter runs down.")]
        [Min(1f)] public float freshFullNights = 4f;
        [Tooltip("Length of the young sprouts compared with the grass around the patch.")]
        [Range(0f, 1f)] public float freshSproutLength = 0.4f;
        [Tooltip("Share of the blades that stand in a new patch.")]
        [Range(0f, 1f)] public float freshSproutShare = 0.35f;

        [Header("Moisture dose visuals (M.3, TDD §4.4, GDD §3.1.4)")]
        [Tooltip("Moisture (0-1) above which standing water patches form on the ground.")]
        [Range(0f, 1f)] public float puddleThreshold = 0.85f;
        [Tooltip("Moisture below this reads as dried (shifts toward the dry tint).")]
        [Range(0f, 1f)] public float dryThreshold = 0.30f;
        public Color moistureDryColor = new Color(0.62f, 0.55f, 0.28f);

        [Tooltip("Moisture where the wet look (darker, more saturated, glossy) starts ramping in. Just above the flat starting/overnight moisture (0.50 ± 0.03 jitter) so untouched grass reads dry.")]
        [Range(0f, 1f)] public float wetStart = 0.52f;
        [Tooltip("Moisture where the wet look is complete. Keep it at or below the puddle threshold so every cell above it is fully wet whether or not water stands on it; lower = a short spray already reads clearly wet.")]
        [Range(0f, 1f)] public float wetFull = 0.75f;
        [Tooltip("Brightness multiplier of fully wet grass (ramped by the wet look, not by raw moisture).")]
        [Range(0.2f, 1f)] public float wetDarken = 0.4f;
        [Tooltip("Extra saturation of fully wet grass (0 = none). Wet grass reads deeper green, never lighter.")]
        [Range(0f, 1f)] public float wetSaturation = 0.35f;
        [Tooltip("Strength of the broad wet sheen (visible from most view angles; tinted by the grass, never white).")]
        [Range(0f, 2f)] public float wetGloss = 0.5f;
        [Tooltip("Broadness of the wet sheen lobe (lower = wider, visible at more angles).")]
        [Range(1f, 32f)] public float wetSheenPower = 6f;

        [Tooltip("Soaked mud under the water, the tone the body fades toward with depth. Linear value: shader globals are not converted.")]
        public Color puddleWaterColor = new Color(0.014f, 0.017f, 0.012f);
        [Tooltip("How much the water body hides the soaked ground beneath: 0 = clear shallow water, 1 = opaque dark water.")]
        [Range(0f, 1f)] public float puddleOpacity = 0.85f;
        [Tooltip("Tree line mirrored at grazing angles; keeps far puddles dark. The sky above it comes from the look of the hour.")]
        public Color puddleTreeColor = new Color(0.02f, 0.034f, 0.014f);
        [Tooltip("Upper limit of the reflection: water stays a hint of sky, never a grey sheet.")]
        [Range(0f, 1f)] public float puddleReflectionMax = 0.3f;
        [Tooltip("Sky reflection strength (multiplies the fresnel term).")]
        [Range(0f, 2f)] public float puddleReflection = 1f;
        [Tooltip("Sun glint strength — glints appear only on ripple crests.")]
        [Range(0f, 4f)] public float puddleSpecular = 1.2f;
        [Tooltip("Sun glint tightness (higher = smaller sparkle points).")]
        [Range(4f, 256f)] public float puddleGlintPower = 140f;
        [Tooltip("Surface ripple: how much noise tilts the water normal (varies glints/reflection).")]
        [Range(0f, 1f)] public float puddleRipple = 0.2f;
        [Tooltip("Size of the water patch noise in meters (patches, not a disc).")]
        public float puddleNoiseScaleM = 0.9f;

        [Header("Puddle coverage curve (moisture → fraction of area under water)")]
        [Tooltip("Approximate covered fraction right at the puddle threshold (scattered patches).")]
        [Range(0f, 1f)] public float puddleCoverageAtThreshold = 0.12f;
        [Tooltip("Approximate covered fraction at moisture 100 (near-continuous sheet).")]
        [Range(0f, 1f)] public float puddleCoverageAtFull = 0.95f;
        [Tooltip("Curve shape between the two: 1 = linear, >1 = water spreads late, <1 = spreads early.")]
        [Range(0.25f, 4f)] public float puddleCoverageExponent = 1.5f;

        [Header("Pattern / stripes (F0.6 — the signature visual, GDD §3.1.2)")]
        [Tooltip("Blade tip offset along the mow direction, as a fraction of blade height.")]
        [Range(0f, 1f)] public float bendAmount01 = 0.45f;
        [Tooltip("How strongly the lighting normal tilts against the bend direction.")]
        [Range(0f, 1f)] public float bendNormalWeight = 0.6f;
        [Range(0f, 1f)] public float bladeSpecStrength = 0.35f;
        public float bladeSpecPower = 24f;
        [Tooltip("Direct view-dependent brightness term on stripes (F0.7 contrast polish), applied to blades and ground alike.")]
        [Range(0f, 0.5f)] public float stripeAlbedoGain = 0.33f;
        [Tooltip("Stripe lighting contribution on the far-LOD ground (stripes must read at distance, TDD §3.3).")]
        [Range(0f, 1f)] public float groundStripeContrast = 0.5f;
        [Range(0f, 1f)] public float groundSpecStrength = 0.2f;
        public float groundSpecPower = 16f;

        [Header("Line paint on blades (M.3.5)")]
        [Tooltip("How white a blade over painted ground gets (0 = paint only on the ground, 1 = fully painted).")]
        [Range(0f, 1f)] public float paintBladeStrength = 1f;
        [Tooltip("Where a blade looks up its paint: 0 = at its root, 1 = at the ground point it visually covers (view-ray projection). 1 keeps lines solid at grazing angles, where blades hide the ground behind them.")]
        [Range(0f, 1f)] public float paintViewProjection01 = 1f;
        [Tooltip("Bias on the distance-based RT_Paint mip level blades sample: negative = crisper but more speckle far away, positive = smoother but fainter.")]
        [Range(-3f, 3f)] public float paintBladeMipBias = 0f;

        [Header("Wind (vertex-only, GkWind.hlsl)")]
        [Tooltip("Sway of a full-grown blade (m). It falls with the square of the blade height, so mown grass stands still.")]
        public float swayAmplitudeM = 0.012f;
        public float swayFrequency = 1.6f;

        private void OnValidate()
        {
            tileSizeM = Mathf.Max(tileSizeM, 1f);
            nearEndM = Mathf.Max(nearEndM, 0f);
            midEndM = Mathf.Max(midEndM, nearEndM);
            farEndM = Mathf.Max(farEndM, midEndM);
            nearDensityPerM2 = Mathf.Max(nearDensityPerM2, 0f);
            midDensityPerM2 = Mathf.Clamp(midDensityPerM2, 0f, nearDensityPerM2);
            maxInstancesPerTile = Mathf.Max(maxInstancesPerTile, 0);
            bladeSpecPower = Mathf.Max(bladeSpecPower, 1f);
            groundSpecPower = Mathf.Max(groundSpecPower, 1f);
        }
    }
}
