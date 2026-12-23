// Stylised sky (M.10a): gradient, sun with halo, soft drifting clouds and a
// far line of hills that closes the horizon. Colours come from LookProfileSO
// through LookController. Clouds are decoration, not weather.
Shader "Greenkeeper/StadiumSky"
{
    Properties
    {
        _SkyBrightness ("Brightness", Float) = 1
        _SkyTop ("Sky Top", Color) = (0.22, 0.45, 0.80, 1)
        _SkyHorizon ("Sky Horizon", Color) = (0.80, 0.85, 0.88, 1)
        _HorizonFalloff ("Horizon Falloff", Range(1, 16)) = 4
        _SunGlow ("Sun Glow", Color) = (1, 0.8, 0.55, 1)
        _CloudColor ("Cloud", Color) = (1, 0.97, 0.93, 1)
        _CloudCover ("Cloud Cover", Range(0, 1)) = 0.4
        _HillColor ("Hills", Color) = (0.42, 0.52, 0.50, 1)
        _GroundColor ("Below Horizon", Color) = (0.75, 0.80, 0.80, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "GrassCommon.hlsl"

            half _SkyBrightness;
            half4 _SkyTop;
            half4 _SkyHorizon;
            half4 _SunGlow;
            half _HorizonFalloff;
            half4 _CloudColor;
            half _CloudCover;
            half4 _HillColor;
            half4 _GroundColor;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.dir = positionOS;
                return output;
            }

            half Clouds(float2 p)
            {
                half n = GkNoise(p) * 0.5 + GkNoise(p * 2.1 + 4.0) * 0.26
                    + GkNoise(p * 4.3 + 9.0) * 0.15 + GkNoise(p * 9.0 + 2.0) * 0.09;
                half cutoff = lerp(0.8, 0.3, _CloudCover);
                return smoothstep(cutoff, cutoff + 0.22, n);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.dir);
                float3 sunDir = _MainLightPosition.xyz;
                float up = saturate(dir.y);

                half3 color = lerp(_SkyHorizon.rgb, _SkyTop.rgb, 1.0 - pow(1.0 - up, _HorizonFalloff));
                half toSun = saturate(dot(dir, sunDir));
                color += _SunGlow.rgb * (pow(toSun, 10.0) * 0.12 + pow(toSun, 80.0) * 0.5);

                float2 cloudPos = dir.xz / (up + 0.18) * 1.6 + _Time.y * 0.004;
                half cloud = Clouds(cloudPos) * smoothstep(0.02, 0.22, dir.y);
                // Edges toward the sun catch its colour.
                half3 cloudLit = _CloudColor.rgb + _SunGlow.rgb * pow(toSun, 4.0) * 0.35;
                color = lerp(color, cloudLit, cloud * 0.85);
                color += _SunGlow.rgb * smoothstep(0.9993, 0.9997, toSun) * 12.0 * (1.0 - cloud);

                // Two hill lines from noise over the compass angle.
                float2 compass = normalize(dir.xz + 1e-5);
                float slope = dir.y / max(length(dir.xz), 1e-3);
                float farHill = 0.035 + 0.055 * GkNoise(compass * 2.6 + 20.0) + 0.012 * GkNoise(compass * 11.0);
                float nearHill = 0.012 + 0.040 * GkNoise(compass * 3.7 + 50.0) + 0.010 * GkNoise(compass * 19.0);
                float edge = fwidth(slope) + 0.0005;
                color = lerp(color, lerp(_HillColor.rgb, _SkyHorizon.rgb, 0.55), smoothstep(edge, -edge, slope - farHill));
                color = lerp(color, lerp(_HillColor.rgb, _SkyHorizon.rgb, 0.2), smoothstep(edge, -edge, slope - nearHill));
                // Hills run on a little below eye level, behind the far edge of
                // the ground plane, so no bright fog line shows between the two.
                color = lerp(color, _GroundColor.rgb, smoothstep(-0.03, -0.04, slope));
                return half4(color * _SkyBrightness, 1.0);
            }
            ENDHLSL
        }
    }
}
