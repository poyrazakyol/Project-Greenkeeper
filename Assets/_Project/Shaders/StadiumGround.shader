// Ground outside the pitch lines (M.10a): the walkable margin, the strip up
// to the fence and the meadow beyond. Zones come from _StadiumPlayHalf
// (StadiumEnvironment), i.e. from the stadium definition. The pitch itself is
// cut out, so nothing overlaps PitchGround. Same grass light as the pitch.
Shader "Greenkeeper/StadiumGround"
{
    Properties
    {
        _SoilColor ("Bare Soil", Color) = (0.34, 0.265, 0.18, 1)
        _MeadowColor ("Meadow", Color) = (0.37, 0.42, 0.15, 1)
        _VergeDryness ("Verge Dryness", Range(0, 1)) = 0.38
        _Wear ("Wear Near Fence", Range(0, 1)) = 0.8
        _VergeBrightness ("Verge Brightness", Range(0.3, 1.2)) = 0.72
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
            half _VergeBrightness;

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
                // At a grazing angle the broad patches squash into bright
                // horizontal bands that read as water: flatten them out there.
                half patchFade = 1.0 - smoothstep(0.04, 0.3, length(fwidth(xz)) * 0.22);
                broad = lerp(0.5, broad, patchFade);
                float2 tuftPos = xz * 14.0;
                half tuftFade = saturate(1.5 - length(fwidth(tuftPos)));
                half tufts = (GkNoise(tuftPos) * 0.55 + GkNoise(tuftPos * 2.3 + 9.0) * 0.45 - 0.5) * tuftFade;

                // Never watered or fed: always some dry blades, more in patches.
                half3 grass = lerp(_GrassHealthyColor.rgb, _GrassDryColor.rgb, _VergeDryness * (0.55 + 0.9 * broad));
                half3 meadow = lerp(_MeadowColor.rgb, _GrassDryColor.rgb, saturate(broad - 0.45) * 0.8);
                half wild = smoothstep(fence - 0.6, fence + 1.5, d);
                half3 albedo = lerp(grass, meadow, wild);
                albedo = lerp(albedo, GkToneVariation(albedo, xz), patchFade);
                // Same root tint and turf texture as the pitch, a step darker
                // and without its gloss: it belongs to the field, not to the play.
                float3 detail = GkGrassDetail(xz);
                // The meadow keeps its own hay green: with the root tint it went
                // dark and blue, and read as water behind the fence.
                albedo *= lerp(_GrassRootTint.rgb * _VergeBrightness, half3(1.0, 1.0, 1.0), wild) * detail.z * (1.0 + tufts * 0.5);

                // Trampled strip where people stand and walk, broken up by noise.
                half strip = smoothstep(_StadiumPlayHalf.z - 1.2, _StadiumPlayHalf.z + 0.8, d)
                    * (1.0 - smoothstep(fence - 1.5, fence + 0.5, d));
                half crumbs = GkNoise(xz * 6.0) * 0.6 + GkNoise(xz * 17.0 + 4.0) * 0.4;
                half worn = smoothstep(0.5, 0.66, broad + (crumbs - 0.5) * 0.4 + strip * 0.2) * strip * _Wear;
                albedo = lerp(albedo, _SoilColor.rgb * (0.7 + 0.5 * crumbs + tufts * 0.5), worn);

                float3 normalWS = normalize(float3(detail.x, 1.0, detail.y));
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                Light mainLight = GetMainLight();
                half shadow = GkMainShadow(input.positionWS);
                half through = GkTranslucency(viewDirWS, mainLight.direction) * 0.25 * (1.0 - worn);
                half3 lit = albedo * (mainLight.color * shadow * (GkWrapDiffuse(normalWS, mainLight.direction) + through)
                    + SampleSH(normalWS));
                lit = GkRainFilm(lit, normalWS, viewDirWS);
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
