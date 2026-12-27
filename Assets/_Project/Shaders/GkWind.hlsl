// Wind shared by the grass blades and PropWind (M.10b). One slow gust field
// travels over the ground; every object adds its own rhythm on top, so nothing
// moves in step. Moves vertices only: normals of the turf, the mowing pattern
// and the lines are untouched.
#ifndef GREENKEEPER_WIND_INCLUDED
#define GREENKEEPER_WIND_INCLUDED

float _GkWind; // 0-1, VisualOptions.Wind (0 = still, also where nobody sets it)

static const float2 GkWindDir = float2(0.8, 0.6);

// 0..1, waves about 40-60 m long that roll across the pitch.
float GkGust(float2 xz)
{
    float t = _Time.y;
    float a = sin(dot(xz, float2(0.115, 0.075)) - t * 0.85);
    float b = sin(dot(xz, float2(-0.045, 0.135)) - t * 0.53 + 1.7);
    return saturate(0.5 + 0.3 * a + 0.2 * b);
}

// Offset (m) of a blade at heightFrac. bladeHeight01: 0 stubble, 1 full grown.
// The square keeps a mown lawn practically still while tall grass waves.
float2 GkBladeWind(float2 rootXz, float phase, float heightFrac, float bladeHeight01, float amplitude, float frequency)
{
    float amount = bladeHeight01 * bladeHeight01 * heightFrac * heightFrac * amplitude * _GkWind;
    float idle = sin(_Time.y * frequency + phase * 6.2831853 + rootXz.x * 0.7 + rootXz.y * 0.5);
    float gust = GkGust(rootXz);
    return GkWindDir * (amount * (idle * (0.5 + 0.7 * gust) + gust * 1.6));
}

// Tree crowns, flags, goal nets. weight: 0 = fixed, 1 = free (vertex colour R).
float3 GkPropWind(float3 positionWS, float3 normalWS, float weight)
{
    float3 origin = GetObjectToWorldMatrix()._m03_m13_m23;
    float phase = frac(origin.x * 0.137 + origin.z * 0.219) * 6.2831853;
    float t = _Time.y;
    float gust = GkGust(origin.xz);
#if defined(_GK_WIND_LEAF)
    // The trunk is stiff, the crown leans with the gust and rustles a little.
    float h = saturate((positionWS.y - origin.y - 2.6) / 4.4);
    float lean = h * (0.05 + 0.13 * gust) * (0.6 + 0.4 * sin(t * (0.9 + 0.25 * sin(phase)) + phase));
    float rustle = sin(t * 2.7 + phase + dot(positionWS, float3(1.9, 1.3, 2.3))) * 0.022 * h * (0.4 + gust);
    return (float3(GkWindDir.x, 0.0, GkWindDir.y) * lean + normalWS * rustle) * (weight * _GkWind);
#elif defined(_GK_WIND_FLAG)
    // Waves run from the pole to the tip; the cloth has no weight at the pole.
    float3 across = normalize(TransformObjectToWorldDir(float3(0.0, 0.0, 1.0)));
    float wave = sin(t * 6.3 - weight * 5.5 + phase) + 0.45 * sin(t * 9.7 - weight * 8.0 + phase * 1.7);
    return (across * (wave * 0.055 * (0.45 + 0.75 * gust)) - float3(0.0, 1.0, 0.0) * (0.05 * (1.0 - gust) * weight))
        * (weight * _GkWind);
#elif defined(_GK_WIND_NET)
    float swell = sin(t * 1.15 + phase + positionWS.x * 0.6) * 0.35 + 0.65 * gust;
    float ripple = sin(t * 2.6 + dot(positionWS, float3(1.7, 2.1, 1.3)));
    float3 push = float3(GkWindDir.x, 0.0, GkWindDir.y);
    return push * ((swell * 0.075 + ripple * 0.014) * weight * _GkWind);
#else
    return 0.0;
#endif
}

#endif
