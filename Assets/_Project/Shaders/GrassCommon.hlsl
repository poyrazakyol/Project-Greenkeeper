// Shared by GrassBlade, PitchGround and StadiumGround (M.10a) so blades, far
// ground and surroundings take the same light, tone variation and gradient.
#ifndef GREENKEEPER_GRASS_COMMON_INCLUDED
#define GREENKEEPER_GRASS_COMMON_INCLUDED

#include "GkWind.hlsl"

// Globals pushed by GrassRenderer (GrassRenderSettingsSO). The tints multiply
// the health colour, so health/moisture/fresh-turf reads stay intact.
half4 _GrassTipTint;
half4 _GrassRootTint;
// x: tone variation, y: translucency, z: diffuse wrap, w: ground detail
half4 _GrassLightParams;
half4 _GrassMownTint;
float4 _GrassMownParams; // x: full height01, y: zero height01, z: blade height curve

// 1 on mown turf, 0 on tall grass.
half GkMown(half height01)
{
    return 1.0 - smoothstep(_GrassMownParams.x, _GrassMownParams.y, height01);
}

// Top-down blade texture (GrassTextureBuilder). RG: normal XZ, B: brightness
// around 0.5, so the mips fade to neutral and the far field keeps its colour.
TEXTURE2D(_GrassDetailTex);
SAMPLER(sampler_GrassDetailTex);
float4 _GrassDetailParams; // x: 1 / tile size (m), y: normal strength

// Contact shadow of the equipped tool (ToolContactShadow). It does not depend
// on the sun, so a tool stands on the grass at any time of day.
float4 _GkContactBox;   // xy: centre XZ, zw: forward XZ
float4 _GkContactShape; // xy: half size, z: softness (m), w: strength (0 = none)

half GkContact(float2 xz)
{
    float2 d = xz - _GkContactBox.xy;
    float2 forward = _GkContactBox.zw;
    float2 q = abs(float2(dot(d, float2(forward.y, -forward.x)), dot(d, forward))) - _GkContactShape.xy;
    float outside = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
    return 1.0 - _GkContactShape.w * (1.0 - smoothstep(-0.35 * _GkContactShape.z, _GkContactShape.z, outside));
}

// xy: normal offset XZ, z: brightness factor. A second, larger and rotated
// read breaks up the tiling.
float3 GkGrassDetail(float2 xz)
{
    float2 uv = xz * _GrassDetailParams.x;
    half4 a = SAMPLE_TEXTURE2D(_GrassDetailTex, sampler_GrassDetailTex, uv);
    float2 uv2 = float2(uv.x * 0.31 - uv.y * 0.22, uv.x * 0.22 + uv.y * 0.31);
    half b = SAMPLE_TEXTURE2D(_GrassDetailTex, sampler_GrassDetailTex, uv2).b;
    half shade = (a.b - 0.5) * 2.0 + (b - 0.5) * 0.7;
    return float3((a.rg * 2.0 - 1.0) * _GrassDetailParams.y, max(1.0 + shade * _GrassLightParams.w, 0.0));
}

// Weather and the sky of the hour (LookController, M.10d).
float4 _GkWeather; // x: film of rain on the turf 0-1, y: rain falling 0-1
half4 _GkSkyTop;
half4 _GkSkyHorizon;

// Rain film: the sky mirrored at a low angle. Unlike the moisture look it does
// not darken the grass, so wet and dry cells still read as such in the rain.
half3 GkRainFilm(half3 lit, float3 normalWS, float3 viewDirWS)
{
    half fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), 5.0);
    half3 sky = lerp(_GkSkyHorizon.rgb, _GkSkyTop.rgb, 0.4);
    return lerp(lit, sky, (0.03 + 0.40 * fresnel) * _GkWeather.x);
}

float GkHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

// Smooth 2D value noise in [0,1].
float GkNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = GkHash21(i);
    float b = GkHash21(i + float2(1.0, 0.0));
    float c = GkHash21(i + float2(0.0, 1.0));
    float d = GkHash21(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// Standing water: x: moisture where it starts, y: moisture over which it gets
// its full depth, z: how far the outline is eaten in, w: 1 / outline scale (m).
float4 _PuddleShape;

// 0 dry … 1 full depth, one connected sheet per flooded area with a soft
// shore. Never above 0 below the threshold, so the picture is the scored
// state. The same value flattens the blades (GrassBlade) and draws the water
// (PitchGround).
half GkPuddle(half moisture, float2 xz)
{
    float over = moisture - _PuddleShape.x;
    if (over <= 0.0)
    {
        return 0.0;
    }
    float outline = GkNoise(xz * _PuddleShape.w) * 0.7 + GkNoise(xz * _PuddleShape.w * 2.6 + 17.0) * 0.3;
    return smoothstep(0.0, 1.0, (over - outline * _PuddleShape.z) / _PuddleShape.y);
}

// Re-laid turf (FreshTurfMap, uploaded by PitchRenderBridge).
// R: re-laid, G: regrowth nights left / 16, B: own height01 (pitch view).
TEXTURE2D(_FreshTurfTex);
SAMPLER(sampler_FreshTurfTex);
half4 _FreshTintColor;
float4 _FreshTintParams; // x: nights that look new, y: sprout length, z: tint, w: sprout share

// x: inside the patch, with an edge torn like a divot's so no grid cell or
// single fork step shows; y: 1 = new, 0 = grown in. s is the texture's RG.
half2 GkFreshTurf(float2 s, float2 xz)
{
    // The slow part bends the outline by up to half a cell and leaves a few old
    // tufts standing inside a wide patch.
    float noise = GkNoise(xz * 1.7 + 5.0) * 0.5 + GkNoise(xz * 6.0) * 0.3 + GkNoise(xz * 21.0 + 4.0) * 0.2;
    half inside = smoothstep(0.42, 0.58, s.r + (noise - 0.5) * 1.5) * smoothstep(0.02, 0.2, s.r);
    half age = saturate(s.g / max(s.r, 0.01) * 16.0 / _FreshTintParams.x);
    return half2(inside, age);
}

// Large soft patches, so a field is never one flat green.
half3 GkToneVariation(half3 albedo, float2 xz)
{
    half tone = (GkNoise(xz * 0.13 + 7.0) * 0.6 + GkNoise(xz * 0.55 + 31.0) * 0.4 - 0.5) * 2.0;
    half amount = tone * _GrassLightParams.x;
    // Lighter patches lean yellow, darker ones blue-green.
    return max(albedo * (1.0 + amount * half3(1.1, 1.0, 0.6)), 0.0);
}

// Main light shadow with URP's distance fade; also usable per vertex.
half GkMainShadow(float3 positionWS)
{
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    half shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(positionWS));
    return lerp(shadow, 1.0h, GetMainLightShadowFade(positionWS));
#else
    return 1.0h;
#endif
}

// Share of the stripe bend that tilts the diffuse light. Kept low: with the sun
// behind the viewer the tilt works against the view-dependent stripe term and
// the stripes would vanish in the afternoon. The specular uses the full bend.
#define GK_DIFFUSE_BEND 0.2

half GkWrapDiffuse(float3 normalWS, float3 lightDir)
{
    half w = _GrassLightParams.z;
    return saturate((dot(normalWS, lightDir) + w) / (1.0 + w));
}

// Light shining through the leaves when looking toward the sun.
half GkTranslucency(float3 viewDirWS, float3 lightDir)
{
    half t = saturate(dot(viewDirWS, -lightDir));
    return t * t * t * _GrassLightParams.y;
}

// Pitch view (M.10b, PitchViewController): while the player holds the key the
// field is coloured for the held tool. Colour AND pattern carry the meaning, so
// it also reads without colour vision. Visual only.
float4 _GkView;      // x: 0 height, 1 lines, 2 moisture, 3 damage; y: blend; z, w: limits
float4 _GkViewArea;  // xy: half pitch size (m)
float4 _GkHoseRing;  // xy: centre XZ, z: radius, w: strength

// The pattern doubles its size with distance, so it neither shimmers far away
// nor turns coarse at the player's feet. x: scale, y: next scale, z: blend.
float3 GkViewScale(float dist)
{
    float level = max(log2(max(dist, 0.1) / 7.0), 0.0);
    float base = exp2(floor(level));
    return float3(base, base * 2.0, smoothstep(0.3, 1.0, frac(level)));
}

half GkHatch(float2 xz, float scale)
{
    float d = abs(frac((xz.x + xz.y) / (0.55 * scale)) - 0.5);
    return smoothstep(0.24, 0.30, d);
}

half GkDots(float2 xz, float scale)
{
    float2 q = frac(xz / (0.42 * scale)) - 0.5;
    return 1.0 - smoothstep(0.20, 0.27, length(q));
}

half GkCross(float2 xz, float scale)
{
    float2 q = abs(frac(xz / (0.5 * scale)) - 0.5);
    return (1.0 - smoothstep(0.06, 0.11, abs(q.x - q.y))) * step(max(q.x, q.y), 0.42);
}

// guideDist: distance to the nearest ideal line (m), only read in line mode.
half3 GkPitchView(half3 color, float2 xz, float2 uv, half4 state, half paint, float guideDist, float dist)
{
    float2 inside = _GkViewArea.xy - abs(xz);
    if (min(inside.x, inside.y) < -0.2)
    {
        return color;
    }
    const half3 kLow = half3(0.92, 0.23, 0.03);
    const half3 kLowDark = half3(0.30, 0.055, 0.01);
    const half3 kHigh = half3(0.06, 0.26, 0.85);
    const half3 kHighLight = half3(0.72, 0.86, 1.0);
    // Whatever is fine is one flat tone for every tool: no puddles, dry patches,
    // stripes or soil behind the marks.
    half3 view = half3(0.155, 0.185, 0.155);
    float3 scale = GkViewScale(dist);

    if (_GkView.x < 0.5 || (_GkView.x > 1.5 && _GkView.x < 2.5))
    {
        half value = state.b;
        if (_GkView.x < 0.5)
        {
            // Re-laid turf keeps the surrounding height in R; show its own.
            half2 own = SAMPLE_TEXTURE2D_LOD(_FreshTurfTex, sampler_FreshTurfTex, uv, 0).rb;
            value = own.x > 0.5 ? min(state.r, own.y) : state.r;
        }
        // The half-step keeps a cell that sits exactly on a limit ideal.
        half low = step(value, _GkView.z - 0.004);
        half high = step(_GkView.w + 0.004, value);
        half hatch = lerp(GkHatch(xz, scale.x), GkHatch(xz, scale.y), scale.z);
        half dots = lerp(GkDots(xz, scale.x), GkDots(xz, scale.y), scale.z);
        view = lerp(view, lerp(kLow, kLowDark, hatch * 0.75), low);
        view = lerp(view, lerp(kHigh, kHighLight, dots), high);
    }
    else if (_GkView.x < 1.5)
    {
        float halfWidth = clamp(dist * 0.0045, 0.09, 0.22);
        half missing = (1.0 - smoothstep(halfWidth * 0.8, halfWidth, guideDist)) * (1.0 - smoothstep(0.08, 0.3, paint));
        half dash = step(frac((xz.x + xz.y) / (1.6 * scale.x)), 0.68);
        view = lerp(view, lerp(kLowDark * 0.5, kLow, dash), missing);
    }
    else
    {
        half damaged = step(_GkView.z + 0.004, state.a);
        half bald = step(_GkView.w + 0.004, state.a);
        // Dark rim where the damage starts to fall off, then hatch or cross.
        half hatch = lerp(GkHatch(xz, scale.x), GkHatch(xz, scale.y), scale.z);
        half cross = lerp(GkCross(xz, scale.x), GkCross(xz, scale.y), scale.z);
        half rim = smoothstep(_GkView.z * 0.80, _GkView.z * 0.95, state.a);
        view = lerp(view, half3(0.012, 0.012, 0.012), rim);
        view = lerp(view, lerp(kLow, kLowDark, hatch * 0.75), damaged);
        view = lerp(view, lerp(kLow, half3(0.012, 0.012, 0.012), cross), bald);
    }
    // White lines stay readable in every mode.
    view = lerp(view, 0.72, smoothstep(0.15, 0.6, paint));
    return lerp(color, view, _GkView.y);
}

// Where the water will land: a thin light ring with a dark outer edge.
half3 GkHoseRing(half3 color, float2 xz, float dist)
{
    float d = length(xz - _GkHoseRing.xy) - _GkHoseRing.z;
    float width = 0.012 + dist * 0.0022;
    half dark = 1.0 - smoothstep(width, width * 2.2, abs(d));
    half light = 1.0 - smoothstep(width * 0.6, width, abs(d));
    color = lerp(color, color * 0.45, dark * _GkHoseRing.w);
    return lerp(color, half3(0.80, 0.92, 1.0), light * _GkHoseRing.w * 0.85);
}

// Fresh line paint (M.10b, WorkFx): RT_PaintWet holds the time of painting.
TEXTURE2D(_PaintWetRt);
SAMPLER(sampler_PaintWetRt);
float4 _GkWetPaint; // x: now, y: 1 / duration, z: strength (0 = off)

half GkPaintWetness(float2 uv)
{
    float painted = SAMPLE_TEXTURE2D_LOD(_PaintWetRt, sampler_PaintWetRt, uv, 0).r;
    half left = saturate(1.0 - (_GkWetPaint.x - painted) * _GkWetPaint.y);
    return smoothstep(0.0, 0.6, left) * _GkWetPaint.z;
}

// Wet paint: a shade deeper, with the sky and the sun mirrored in it.
half3 GkWetPaintLook(half3 dry, half wet, float2 xz, float3 normalWS, float3 viewDirWS, float3 halfDir, half3 sun, half3 ambient)
{
    half nDotH = saturate(dot(normalWS, halfDir));
    half fresnel = pow(1.0 - saturate(dot(normalWS, viewDirWS)), 4.0);
    half3 shine = sun * (pow(nDotH, 60.0) * 1.6 + pow(nDotH, 10.0) * 0.22) + ambient * half3(0.5, 0.7, 1.0) * fresnel * 0.9;
    // Glints that wander with the viewer, so it reads as wet from any side.
    half glint = smoothstep(0.60, 0.78, GkNoise(xz * 11.0 + viewDirWS.xz * 7.0));
    shine += glint * (sun * 0.45 + ambient * 0.4);
    return lerp(dry, dry * half3(0.60, 0.67, 0.76) + shine, wet);
}

// Line paint: matte white that takes the scene light, sun colour and shadow.
half3 GkPaintLit(half3 lightColor, half diffuse, half shadow, half3 ambient)
{
    return 0.82 * (lightColor * diffuse * shadow + ambient);
}

#endif
