// Pitch ground shader: the far-LOD half of the grass system (TDD §3.3 —
// beyond the blade bands the ground itself shows grass color by sampling the
// same RT_GrassState, so stripes/tints read at distance). Uses the shared
// color globals pushed by GrassRenderer so blades and ground match.
// RT_Paint sampling (line paint) arrives with M.2.
Shader "Greenkeeper/PitchGround"
{
    Properties
    {
        _DamageColor ("Damaged Soil Color", Color) = (0.30, 0.225, 0.15, 1)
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
            Name "GroundForward"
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

            TEXTURE2D(_GrassStateRt);
            SAMPLER(sampler_GrassStateRt);
            TEXTURE2D(_PatternRt);
            SAMPLER(sampler_PatternRt);
            TEXTURE2D(_PaintRt);
            SAMPLER(sampler_PaintRt);
            // Ghost guide (M.3.5, globals from PitchLineGuide).
            TEXTURE2D(_LineGuideTex);
            SAMPLER(sampler_LineGuideTex);
            half4 _LineGuideColor;
            half _LineGuideStrength;
            float4 _LineGuideParams;    // x: field range, y: half width, z: softness, w: blade half width
            float4 _PitchUvTransform;
            half4 _GrassHealthyColor;
            half4 _GrassDryColor;
            half _GrassMoistureDarken;
            // Stripe params pushed as globals by GrassRenderer (F0.6).
            half _GroundStripeContrast;
            half _GroundSpecStrength;
            half _GroundSpecPower;
            half _GroundBendNormalWeight;
            half _GroundStripeAlbedoGain;
            // Moisture dose visuals (M.3, shared globals).
            half _PuddleThreshold;
            half _DryThreshold;
            half4 _MoistureDryColor;
            // Fresh turf (M.6, globals from GrassRenderer): x = full height01,
            // y = zero height01, z = strength. Reseeded cells read light green
            // on the ground too, since 8 mm blades barely show.
            half _WetStart;
            half _WetFull;
            half _WetDarken;
            half _WetSaturation;
            half _WetGloss;
            half _WetSheenPower;
            half4 _PuddleWaterColor;
            half _PuddleOpacity;
            half4 _PuddleTreeColor;
            half _PuddleReflectionMax;
            half _PuddleSpecular;
            half _PuddleGlintPower;
            half _PuddleReflection;
            half _PuddleRipple;
            float _PuddleNoiseScale;
            half _PuddleCoverageAtThreshold;
            half _PuddleCoverageAtFull;
            half _PuddleCoverageExponent;

            half4 _DamageColor;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            // Rings of single drops on standing water (M.10d), as a normal offset.
            float2 RainRings(float2 xz, float t)
            {
                float2 p = xz * 4.5;
                float2 cell = floor(p);
                float h = GkHash21(cell);
                float phase = frac(t * (1.1 + 0.6 * h) + h * 7.0);
                float2 d = frac(p) - 0.5 - (float2(GkHash21(cell + 17.0), GkHash21(cell + 31.0)) - 0.5) * 0.4;
                float r = length(d);
                float wave = r - phase * 0.4;
                return d / max(r, 1e-3) * sin(wave * 50.0) * smoothstep(0.09, 0.0, abs(wave)) * (1.0 - phase);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 pitchUv = input.positionWS.xz * _PitchUvTransform.zw + _PitchUvTransform.xy;
                half4 state = SAMPLE_TEXTURE2D(_GrassStateRt, sampler_GrassStateRt, pitchUv);

                // Moisture (B) mirrors the CPU grid (PitchRenderBridge sync).
                // Wet ramp completes at the puddle threshold, so the whole
                // >threshold area reads fully wet; the noise below only decides
                // where water actually stands.
                half moisture = state.b;
                half wet = smoothstep(_WetStart, _WetFull, moisture);

                half3 albedo = lerp(_GrassDryColor.rgb, _GrassHealthyColor.rgb, state.g);
                // Re-laid turf: tinted before the shared tints, like the blades, so a
                // repaired patch differs from its surroundings by age only.
                half2 relaid = 0.0;
                float2 freshTex = SAMPLE_TEXTURE2D(_FreshTurfTex, sampler_FreshTurfTex, pitchUv).rg;
                if (freshTex.r > 0.01)
                {
                    relaid = GkFreshTurf(freshTex, input.positionWS.xz);
                }
                half fresh = relaid.x * relaid.y;
                albedo = lerp(albedo, _FreshTintColor.rgb, fresh * _FreshTintParams.z);
                albedo *= lerp(1.0, _GrassMoistureDarken, moisture);
                albedo *= lerp(1.0, _WetDarken, wet); // watered ground reads clearly darker
                albedo = GkToneVariation(albedo, input.positionWS.xz);
                albedo *= _GrassRootTint.rgb; // same as the blade roots (GrassBlade)
                // Mown turf seen from above: single blades close up, neutral far away.
                float3 detail = GkGrassDetail(input.positionWS.xz);
                half mown = GkMown(state.r);
                // Mown turf is even, so its texture is finer than that of tall grass.
                albedo *= lerp(1.0, _GrassMownTint.rgb, mown) * lerp(detail.z, 1.0, mown * 0.55);

                // Damage (A): torn turf. Noise breaks up the grid cell outline,
                // the bare core is crumbly soil, light damage only thins the
                // grass. Undamaged ground (A = 0) can never show soil.
                float2 xz = input.positionWS.xz;
                half crumbs = GkNoise(xz * 8.0) * 0.55 + GkNoise(xz * 21.0 + 4.0) * 0.45;
                half bare = smoothstep(0.30, 0.52, state.a + (crumbs - 0.5) * 0.55);
                float2 clodPos = xz * 60.0;
                half clodFade = saturate(1.5 - length(fwidth(clodPos)));
                half clods = (GkNoise(clodPos) - 0.5) * clodFade;
                half3 soil = _DamageColor.rgb * (0.62 + 0.7 * crumbs + 0.7 * clods);
                albedo = lerp(albedo, lerp(albedo, soil, 0.5), state.a);
                // Soil dressing shows between the young blades of a fresh patch,
                // less so in a mown lawn, where the patch is as short as the rest.
                albedo = lerp(albedo, soil, fresh * lerp(0.45, 0.2, mown) * smoothstep(0.58, 0.8, crumbs + clods * 0.5));
                // Tall grass around the patch shades its edge.
                albedo *= 1.0 - 1.2 * relaid.x * (1.0 - relaid.x) * relaid.y * (1.0 - mown);
                albedo = lerp(albedo, soil, bare);
                // The hole lies below the turf: its edge is in shade.
                albedo *= 1.0 - 1.6 * bare * (1.0 - bare);

                // Wet soil/grass base: deeper, more saturated (never lighter).
                half luma = dot(albedo, half3(0.299, 0.587, 0.114));
                albedo = max(lerp(luma.xxx, albedo, 1.0 + _WetSaturation * wet), 0.0);

                // Dry tint, soft ramp below the dry threshold.
                half dry = 1.0 - smoothstep(_DryThreshold * 0.5, _DryThreshold, moisture);
                albedo = lerp(albedo, _MoistureDryColor.rgb, dry * 0.7);

                // Standing water (moisture > puddle threshold): the covered
                // fraction follows the SO coverage curve — scattered patches at
                // the threshold, a near-continuous sheet toward 100 — and the
                // noise decides where inside the area the water sits.
                half overflow01 = saturate((moisture - _PuddleThreshold) / max(1.0 - _PuddleThreshold, 0.001));
                half coverage = lerp(_PuddleCoverageAtThreshold, _PuddleCoverageAtFull,
                    pow(overflow01, _PuddleCoverageExponent));
                // Approximate inverse of the noise distribution: covered
                // fraction -> noise cutoff (noise mostly spans ~0.15-0.85).
                half cutoff = lerp(0.85, 0.15, coverage);
                half presence = smoothstep(_PuddleThreshold, _PuddleThreshold + 0.02, moisture);
                float2 noisePos = input.positionWS.xz / _PuddleNoiseScale;
                half noise = GkNoise(noisePos) * 0.65 + GkNoise(noisePos * 2.3 + 17.0) * 0.35;
                half puddle = smoothstep(cutoff, cutoff + 0.06, noise) * presence;
                // The water deepens toward the middle, so it has no even fill.
                half depth = smoothstep(cutoff, cutoff + 0.30, noise);

                // Soaked rim just outside each patch: darker wet soil, so the
                // water edge reads as a waterline instead of a cut-out.
                half rim = saturate(smoothstep(cutoff - 0.15, cutoff, noise) * presence - puddle);
                albedo *= lerp(1.0, 0.7, rim);

                // Far-LOD stripes (F0.6/TDD §3.3): beyond the blade bands the
                // stripes are read from this texture pass. Same bent-normal
                // model as GrassBlade so the band transition stays coherent.
                float2 patternDir = SAMPLE_TEXTURE2D(_PatternRt, sampler_PatternRt, pitchUv).rg;
                float2 bendDir = patternDir * _GroundStripeContrast;

                float3 normalWS = normalize(input.normalWS + float3(detail.x, 0.0, detail.y) * (1.0 - bare));
                // Relief of the torn soil from its height, in screen space.
                float relief = (bare * (crumbs * 0.05 - 0.04) + bare * clods * 0.012) * clodFade;
                float3 dpdx = ddx(input.positionWS), dpdy = ddy(input.positionWS);
                float3 r1 = cross(dpdy, input.normalWS), r2 = cross(input.normalWS, dpdx);
                float det = dot(dpdx, r1);
                normalWS = normalize(normalWS - (ddx(relief) * r1 + ddy(relief) * r2) / (abs(det) + 1e-7) * sign(det));
                float3 bendTilt = float3(-bendDir.x, 0.0, -bendDir.y) * _GroundBendNormalWeight;
                float3 diffuseNormalWS = normalize(normalWS + bendTilt * GK_DIFFUSE_BEND);
                normalWS = normalize(normalWS + bendTilt);

                Light mainLight = GetMainLight();
                half shadow = GkMainShadow(input.positionWS);
                half diffuse = GkWrapDiffuse(diffuseNormalWS, mainLight.direction);
                half3 ambient = SampleSH(diffuseNormalWS);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                // Stripe specular + a broad wet sheen; both multiply albedo,
                // so wet ground darkens/glosses but does not whiten.
                half nDotH = saturate(dot(normalWS, halfDir));
                half specular = pow(nDotH, _GroundSpecPower) * _GroundSpecStrength * length(bendDir)
                    + pow(nDotH, _WetSheenPower) * wet * _WetGloss;
                half through = GkTranslucency(viewDirWS, mainLight.direction) * 0.5 * (1.0 - bare);
                half3 lighting = mainLight.color * shadow * (diffuse + specular + through) + ambient;

                // Direct albedo stripe term, same model as GrassBlade (F0.7).
                float2 viewXz = viewDirWS.xz / max(length(viewDirWS.xz), 1e-4);
                albedo *= 1.0 + _GroundStripeAlbedoGain * dot(patternDir, viewXz) * (1.0 - bare);

                half3 lit = albedo * lighting;
                if (_GkWeather.x > 0.001)
                {
                    lit = GkRainFilm(lit, normalWS, viewDirWS);
                }

                // Water surface: soaked, dark ground under a thin film. The body
                // is the ground seen through the water, pulled toward the dark
                // mud tone with depth. The film mirrors the scene without a
                // probe: the tree line low over the horizon (so far puddles
                // stay dark), above it the sky of the hour with soft clouds.
                // Fresnel, capped, keeps it a hint; sun glints sit on crests.
                float2 ripplePos = input.positionWS.xz / max(_PuddleNoiseScale * 0.35, 0.05);
                float t = _Time.y;
                float rippleA = GkNoise(ripplePos + float2(t * 0.35, 0.0));
                float rippleB = GkNoise(ripplePos * 1.3 + float2(31.0, t * 0.3));
                float2 slope = (float2(rippleA, rippleB) - 0.5) * _PuddleRipple;
                if (_GkWeather.y > 0.001 && puddle > 0.01)
                {
                    float ringFade = saturate(1.5 - length(fwidth(input.positionWS.xz)) * 12.0);
                    slope += (RainRings(input.positionWS.xz, t) + RainRings(input.positionWS.zx * 1.3 + 5.0, t * 1.1)) * 0.45 * _GkWeather.y * ringFade;
                }
                float3 waterN = normalize(float3(slope.x, 1.0, slope.y));
                half crest = smoothstep(0.62, 0.8, (rippleA + rippleB) * 0.5);

                half waterLambert = saturate(dot(waterN, mainLight.direction)) * 0.5 + 0.5;
                half3 deep = _PuddleWaterColor.rgb * (mainLight.color * waterLambert * shadow + SampleSH(waterN));
                half3 body = lerp(lit * 0.55, deep, _PuddleOpacity * (0.45 + 0.55 * depth));
                half fresnel = 0.02 + 0.98 * pow(1.0 - saturate(dot(waterN, viewDirWS)), 5.0);
                fresnel = min(fresnel * _PuddleReflection, _PuddleReflectionMax);
                float3 mirrored = reflect(-viewDirWS, waterN);
                half up = saturate(mirrored.y);
                half3 sky = lerp(_GkSkyHorizon.rgb, _GkSkyTop.rgb, saturate(up * 2.2));
                half cloud = GkNoise(mirrored.xz / (up + 0.25) * 2.4 + 9.0);
                sky *= 0.62 + 0.55 * smoothstep(0.35, 0.75, cloud);
                half3 trees = _PuddleTreeColor.rgb * (mainLight.color + ambient);
                sky = lerp(trees, sky, smoothstep(0.10, 0.26, up + (cloud - 0.5) * 0.08));
                half glint = pow(saturate(dot(waterN, halfDir)), _PuddleGlintPower) * _PuddleSpecular * crest;
                half3 waterLit = lerp(body, sky, fresnel)
                    + mainLight.color * glint * shadow;
                lit = lerp(lit, waterLit, puddle);

                // Paint lines (M.2): RT_Paint.r is coverage; overlay white,
                // lit by the same main light so lines sit in the scene.
                half paint = SAMPLE_TEXTURE2D(_PaintRt, sampler_PaintRt, pitchUv).r;

                // Ghost guide (M.3.5): the ideal lines as a translucent tint,
                // scaled by the equipped liner's guidance strength and faded
                // out where the line is already painted.
                // The texture is an offset field (vector to the nearest ideal
                // line); its length is the distance, drawn as a thin "taut
                // string" whose soft edge lies inside the guide width. The
                // edge never gets sharper than a pixel (fwidth), so the thin
                // line dims with distance instead of shimmering.
                float2 guideOffset = (SAMPLE_TEXTURE2D_LOD(_LineGuideTex, sampler_LineGuideTex, pitchUv, 0).rg
                    * 2.0 - 1.0) * _LineGuideParams.x;
                float guideDist = length(guideOffset);
                float guideSoft = max(_LineGuideParams.z, fwidth(guideDist));
                half guide = saturate((_LineGuideParams.y - guideDist) / guideSoft);
                lit = lerp(lit, _LineGuideColor.rgb,
                    guide * _LineGuideStrength * (1.0 - smoothstep(0.0, 0.5, paint)));

                half3 paintLit = GkPaintLit(mainLight.color, diffuse, shadow, ambient);
                if (paint > 0.02 && _GkWetPaint.z > 0.0)
                {
                    paintLit = GkWetPaintLook(paintLit, GkPaintWetness(pitchUv), xz,
                        normalize(float3(detail.x * 0.4, 1.0, detail.y * 0.4)), viewDirWS, halfDir,
                        mainLight.color * shadow, ambient);
                }
                lit = lerp(lit, paintLit, paint);

                // Pitch view and hose ring (M.10b), same functions as the blades.
                float viewDist = distance(_WorldSpaceCameraPos, input.positionWS);
                if (_GkView.y > 0.001)
                {
                    lit = GkPitchView(lit, xz, pitchUv, state, paint, guideDist, viewDist);
                }
                if (_GkHoseRing.w > 0.001)
                {
                    lit = GkHoseRing(lit, xz, viewDist);
                }
            #if defined(_SCREEN_SPACE_OCCLUSION)
                lit *= SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
            #endif
                lit *= GkContact(input.positionWS.xz);
                lit = MixFog(lit, input.fog);

                return half4(lit, 1.0);
            }
            ENDHLSL
        }
        // SSAO reads depth and normals: the ground takes part, the blades do not.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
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
            #pragma vertex DepthVert
            #pragma fragment DepthNormalsFrag
            #include "GroundDepthPass.hlsl"
            ENDHLSL
        }
    }
}
