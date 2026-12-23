// Shared by GrassBlade, PitchGround and StadiumGround (M.10a) so blades, far
// ground and surroundings take the same light, tone variation and gradient.
#ifndef GREENKEEPER_GRASS_COMMON_INCLUDED
#define GREENKEEPER_GRASS_COMMON_INCLUDED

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

// Re-laid turf (FreshTurfMap, uploaded by PitchRenderBridge).
// R: re-laid, G: regrowth nights left / 16.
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

// Line paint: matte white that takes the scene light, sun colour and shadow.
half3 GkPaintLit(half3 lightColor, half diffuse, half shadow, half3 ambient)
{
    return 0.82 * (lightColor * diffuse * shadow + ambient);
}

#endif
