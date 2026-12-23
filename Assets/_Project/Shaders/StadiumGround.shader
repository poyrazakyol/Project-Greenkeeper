// Ground outside the pitch lines (M.10a): the walkable margin, the strip up
// to the fence and the meadow beyond. Zones come from _StadiumPlayHalf
// (StadiumEnvironment), i.e. from the stadium definition. The pitch itself is
// cut out, so nothing overlaps PitchGround. Same grass light as the pitch.
Shader "Greenkeeper/StadiumGround"
{
    Properties
    {
        _SoilColor ("Bare Soil", Color) = (0.42, 0.32, 0.21, 1)
        _MeadowColor ("Meadow", Color) = (0.24, 0.40, 0.13, 1)
        _VergeDryness ("Verge Dryness", Range(0, 1)) = 0.3
        _Wear ("Wear Near Fence", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }
        Pass
        {
            Name "SurroundForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "GrassCommon.hlsl"

            float4 _StadiumPlayHalf; // xy: play-area half size, z: margin, w: boundary to fence
            half4 _GrassHealthyColor;
            half4 _GrassDryColor;
            half4 _SoilColor;
            half4 _MeadowColor;
            half _VergeDryness;
            half _Wear;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fog : TEXCOORD1;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 xz = input.positionWS.xz;
                float2 outside = abs(xz) - (_StadiumPlayHalf.xy - _StadiumPlayHalf.z);
                clip(max(outside.x, outside.y));
                // Metres from the touchline / goal line.
                float d = length(max(outside, 0.0));
                float fence = _StadiumPlayHalf.z + _StadiumPlayHalf.w;

                float broad = GkNoise(xz * 0.22 + 3.0) * 0.65 + GkNoise(xz * 0.9 + 11.0) * 0.35;
                float2 tuftPos = xz * 14.0;
                half tuftFade = saturate(1.5 - length(fwidth(tuftPos)));
                half tufts = (GkNoise(tuftPos) * 0.55 + GkNoise(tuftPos * 2.3 + 9.0) * 0.45 - 0.5) * tuftFade;

                half3 grass = lerp(_GrassHealthyColor.rgb, _GrassDryColor.rgb, _VergeDryness * broad);
                half3 meadow = lerp(_MeadowColor.rgb, _GrassDryColor.rgb, saturate(broad - 0.45) * 0.8);
                half3 albedo = lerp(grass, meadow, smoothstep(fence - 0.6, fence + 1.5, d));
                albedo = GkToneVariation(albedo, xz);
                albedo *= lerp(_GrassRootTint.rgb, _GrassTipTint.rgb, 0.5) * (1.0 + tufts * 0.9);

                // Trampled strip where people stand and walk, broken up by noise.
                half strip = smoothstep(_StadiumPlayHalf.z - 1.2, _StadiumPlayHalf.z + 0.8, d)
                    * (1.0 - smoothstep(fence - 1.5, fence + 0.5, d));
                half worn = smoothstep(0.45, 0.7, broad + tufts * 0.35 + strip * 0.25) * strip * _Wear;
                albedo = lerp(albedo, _SoilColor.rgb * (1.0 + tufts * 0.5), worn);

                float3 normalWS = float3(0.0, 1.0, 0.0);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                Light mainLight = GetMainLight();
                half shadow = GkMainShadow(input.positionWS);
                half through = GkTranslucency(viewDirWS, mainLight.direction) * 0.4 * (1.0 - worn);
                half3 lit = albedo * (mainLight.color * shadow * (GkWrapDiffuse(normalWS, mainLight.direction) + through)
                    + SampleSH(normalWS));
            #if defined(_SCREEN_SPACE_OCCLUSION)
                lit *= SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
            #endif
                lit *= GkContact(xz);
                return half4(MixFog(lit, input.fog), 1.0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #define GK_CLIP_PITCH
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "GroundDepthPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #define GK_CLIP_PITCH
            #pragma vertex DepthVert
            #pragma fragment DepthNormalsFrag
            #include "GroundDepthPass.hlsl"
            ENDHLSL
        }
    }
}
