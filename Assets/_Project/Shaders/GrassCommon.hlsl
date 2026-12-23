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

// Large soft patches, so a field is never one flat green.
half3 GkToneVariation(half3 albedo, float2 xz)
{
    half tone = (GkNoise(xz * 0.13 + 7.0) * 0.6 + GkNoise(xz * 0.55 + 31.0) * 0.4 - 0.5) * 2.0;
    half amount = tone * _GrassLightParams.x;
    // Lighter patches lean yellow, darker ones blue-green.
    return max(albedo * (1.0 + amount * half3(1.25, 1.0, 0.5)), 0.0);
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
