// Instanced grass blade shader (TDD §3.3). Blade root positions are derived
// from the instance id with a per-tile hash stream — no per-instance CPU
// buffers. The vertex stage samples RT_GrassState (R: height -> blade scale,
// G: health / B: moisture -> color, A: damage -> blade cull) and applies a
// cheap idle sway. Lighting is per vertex (M.10a): wrapped diffuse with the
// main light shadow, root-to-tip tint, translucency and ambient SH.
// RT_Pattern drives the stripe bend (F0.6). RT_Paint whitens blades over
// painted lines and the line guide mask tints them with the ghost color
// (M.3.5) — both looked up at the ground point the vertex visually covers.
Shader "Greenkeeper/GrassBlade"
{
    Properties
    {
        _BladeWidth ("Blade Width (m)", Float) = 0.014
        _BladeHeightAtMax ("Blade Height At Max State (m)", Float) = 0.09
        _HeightJitter ("Height Jitter", Range(0, 0.5)) = 0.2
        _WidthJitter ("Width Jitter", Range(0, 0.5)) = 0.25
        _RootDarken ("Root Darken", Range(0, 1)) = 0.55
        _DamageThreshold ("Damage Discard Threshold", Range(0, 1)) = 0.5
        _SwayAmp ("Sway Amplitude (m)", Float) = 0.008
        _SwayFreq ("Sway Frequency", Float) = 1.6
        _BendAmount ("Pattern Bend Amount", Range(0, 1)) = 0.35
        _BendNormalWeight ("Bend Normal Weight", Range(0, 1)) = 0.6
        _SpecStrength ("Specular Strength", Range(0, 1)) = 0.25
        _SpecPower ("Specular Power", Float) = 24
        _StripeAlbedoGain ("Stripe Albedo Gain", Range(0, 0.5)) = 0.18
        _PaintBladeStrength ("Paint On Blades", Range(0, 1)) = 1
        _PaintViewProjection ("Paint View Projection", Range(0, 1)) = 1
        _PaintBladeMipBias ("Paint Mip Bias", Range(-3, 3)) = 0
        _LodTintOn ("LOD Debug Tint", Float) = 0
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
            Name "GrassForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "GrassCommon.hlsl"

            // Bound as globals by PitchRenderBridge / GrassRenderer.
            TEXTURE2D(_GrassStateRt);
            SAMPLER(sampler_GrassStateRt);
            TEXTURE2D(_PatternRt);
            SAMPLER(sampler_PatternRt);
            TEXTURE2D(_PaintRt);
            SAMPLER(sampler_PaintRt);
            // Ghost guide (M.3.5, globals from PitchLineGuide). Strength 0
            // (liner not equipped) skips the fetch entirely.
            TEXTURE2D(_LineGuideTex);
            SAMPLER(sampler_LineGuideTex);
            half4 _LineGuideColor;
            half _LineGuideStrength;
            float4 _LineGuideParams;    // x: field range, y: half width, z: softness, w: blade half width
            float4 _PitchUvTransform;   // uv = worldXZ * zw + xy
            half4 _GrassHealthyColor;
            half4 _GrassDryColor;
            half _GrassMoistureDarken;
            // Moisture dose visuals (M.3, globals from GrassRenderer). Blades
            // only darken/saturate/gloss when wet; standing water is drawn on
            // the ground (PitchGround), never by whitening blades.
            half _DryThreshold;
            half4 _MoistureDryColor;
            // Fresh turf (M.6, globals from GrassRenderer): x = full height01,
            // y = zero height01, z = strength.
            half _WetStart;
            half _WetFull;
            half _WetDarken;
            half _WetSaturation;
            half _WetGloss;
            half _WetSheenPower;

            // Material-level (set once from GrassRenderSettingsSO).
            float _BladeWidth;
            float _BladeHeightAtMax;
            float _HeightJitter;
            float _WidthJitter;
            half _RootDarken;
            float _DamageThreshold;
            float _SwayAmp;
            float _SwayFreq;
            float _BendAmount;
            float _BendNormalWeight;
            float _SpecStrength;
            float _SpecPower;
            float _StripeAlbedoGain;
            float _PaintBladeStrength;
            float _PaintViewProjection;
            float _PaintBladeMipBias;
            float _PaintTexelM;         // global: world size of one RT_Paint texel
            float _LodTintOn;

            // Per-draw (MaterialPropertyBlock, one per tile).
            float4 _TileOriginSize;     // xy: tile origin XZ, zw: tile size
            float _TileSeed;
            float _WidthScale;
            half4 _LodTintColor;

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                uint instanceID : SV_InstanceID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 color : COLOR0;
                half fog : TEXCOORD0;
            };

            float Hash01(uint n)
            {
                // PCG-style integer hash -> [0, 1)
                n = n * 747796405u + 2891336453u;
                n = ((n >> ((n >> 28) + 4u)) ^ n) * 277803737u;
                n = (n >> 22) ^ n;
                return n * (1.0 / 4294967296.0);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;

                uint seed = (uint)_TileSeed + input.instanceID * 8u;
                float hx = Hash01(seed);
                float hz = Hash01(seed + 1u);
                float hRot = Hash01(seed + 2u);
                float hHeight = Hash01(seed + 3u);
                float hWidth = Hash01(seed + 4u);
                float hPhase = Hash01(seed + 5u);
                float hTone = Hash01(seed + 6u);

                float2 rootXz = _TileOriginSize.xy + float2(hx, hz) * _TileOriginSize.zw;
                float2 pitchUv = rootXz * _PitchUvTransform.zw + _PitchUvTransform.xy;
                float4 state = SAMPLE_TEXTURE2D_LOD(_GrassStateRt, sampler_GrassStateRt, pitchUv, 0);
                // Mow direction (F0.6): zero where never mowed -> upright blade.
                float2 bendDir = SAMPLE_TEXTURE2D_LOD(_PatternRt, sampler_PatternRt, pitchUv, 0).rg;

                float bladeHeight = pow(max(state.r, 0.0), _GrassMownParams.z) * _BladeHeightAtMax * (1.0 + (hHeight * 2.0 - 1.0) * _HeightJitter);
                float bladeWidth = _BladeWidth * _WidthScale * (1.0 + (hWidth * 2.0 - 1.0) * _WidthJitter);
                if (state.a > _DamageThreshold)
                {
                    // Bald spot: collapse the blade to a degenerate triangle.
                    bladeHeight = 0.0;
                    bladeWidth = 0.0;
                }

                // Re-laid turf: a few short sprouts, and the tall grass around it
                // leans in over the edge.
                half fresh = 0.0;
                float2 lean = 0.0;
                float2 freshTex = SAMPLE_TEXTURE2D_LOD(_FreshTurfTex, sampler_FreshTurfTex, pitchUv, 0).rg;
                if (freshTex.r > 0.01)
                {
                    half2 relaid = GkFreshTurf(freshTex, rootXz);
                    fresh = relaid.x * relaid.y;
                    float2 du = 0.2 * _PitchUvTransform.zw;
                    float2 inward = float2(
                        SAMPLE_TEXTURE2D_LOD(_FreshTurfTex, sampler_FreshTurfTex, pitchUv + float2(du.x, 0.0), 0).r,
                        SAMPLE_TEXTURE2D_LOD(_FreshTurfTex, sampler_FreshTurfTex, pitchUv + float2(0.0, du.y), 0).r) - freshTex.r;
                    lean = inward / (length(inward) + 0.05) * (1.0 - relaid.x) * smoothstep(0.03, 0.3, freshTex.r) * relaid.y;
                    bladeHeight *= lerp(1.0, _FreshTintParams.y * (0.6 + 0.8 * hHeight), fresh);
                    if (Hash01(seed + 7u) > lerp(1.0, _FreshTintParams.w, fresh))
                    {
                        bladeHeight = 0.0;
                        bladeWidth = 0.0;
                    }
                }

                // Under standing water: the blades lie flat and thin out toward
                // the middle, a few tips break the surface near the shore.
                half water = GkPuddle(state.b, rootXz);
                if (water > 0.0)
                {
                    bladeHeight *= 1.0 - 0.75 * water;
                    if (hTone < water * 1.6)
                    {
                        bladeHeight = 0.0;
                        bladeWidth = 0.0;
                    }
                }

                float sinR, cosR;
                sincos(hRot * 6.2831853, sinR, cosR);
                float2 widthDirXz = float2(cosR, sinR);

                float heightFrac = input.uv.y;
                float2 sway = GkBladeWind(rootXz, hPhase, heightFrac, bladeHeight / _BladeHeightAtMax, _SwayAmp, _SwayFreq);

                // Geometric bend (F0.6): the tip leans along the mow direction;
                // sway rides on top of the static lean.
                float2 bendOffset = (bendDir * _BendAmount + lean) * (bladeHeight * heightFrac * heightFrac);

                float3 positionWS;
                positionWS.xz = rootXz
                    + widthDirXz * (input.positionOS.x * bladeWidth)
                    + bendOffset
                    + sway;
                positionWS.y = input.positionOS.y * bladeHeight;
                output.positionCS = TransformWorldToHClip(positionWS);

                // Per-vertex lighting, 4 verts per blade keeps it cheap. The
                // normal tilts AGAINST the bend (real lawn optics): the
                // specular/diffuse angle difference is what draws the stripes
                // (TDD §3.3 — the signature visual).
                // Mostly up: a blade takes the light of the turf it stands in, so
                // short grass has no dark specks from blades facing away.
                float3 normalWS = lerp(float3(widthDirXz.y, 0.0, -widthDirXz.x), float3(0.0, 1.0, 0.0), 0.88);
                float3 bendTilt = float3(-bendDir.x, 0.0, -bendDir.y) * _BendNormalWeight;
                float3 diffuseNormalWS = normalize(normalWS + bendTilt * GK_DIFFUSE_BEND);
                normalWS = normalize(normalWS + bendTilt);

                Light mainLight = GetMainLight();
                // Shadow per vertex: a blade is a few pixels wide, so the blade
                // field itself resolves the shadow edge.
                half shadow = GkMainShadow(positionWS + float3(0.0, 0.02, 0.0));
                half diffuse = GkWrapDiffuse(diffuseNormalWS, mainLight.direction);
                half3 ambient = SampleSH(diffuseNormalWS);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(positionWS));
                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                // Wetness (GDD §3.1.4): 0 at the flat baseline (_WetStart),
                // 1 at the puddle threshold (_WetFull) — every cell above it
                // reads fully wet whether or not water stands there.
                half moisture = state.b;
                half wet = smoothstep(_WetStart, _WetFull, moisture);

                // Narrow stripe specular plus a broad wet sheen visible from
                // most angles. Both multiply albedo below, so the sheen is a
                // green gloss and can never whiten the blade.
                half nDotH = saturate(dot(normalWS, halfDir));
                half specular = pow(nDotH, _SpecPower) * _SpecStrength
                    + pow(nDotH, _WetSheenPower) * wet * _WetGloss;
                half through = GkTranslucency(viewDirWS, mainLight.direction) * heightFrac;
                half3 lighting = mainLight.color * shadow * (diffuse + specular + through) + ambient;

                half3 albedo = lerp(_GrassDryColor.rgb, _GrassHealthyColor.rgb, state.g);
                // Re-laid turf (M.6) is a touch lighter until it has grown in.
                albedo = lerp(albedo, _FreshTintColor.rgb, fresh * _FreshTintParams.z);
                albedo *= lerp(1.0, _GrassMoistureDarken, moisture);
                albedo *= lerp(1.0, _WetDarken, wet); // watered grass reads clearly darker
                albedo = GkToneVariation(albedo, rootXz);
                albedo *= 1.0 + (hTone - 0.5) * _GrassLightParams.x;
                // The root has the ground's colour, so blades grow out of it
                // instead of lying on top; only the tip is lighter.
                albedo *= lerp(_GrassRootTint.rgb, _GrassTipTint.rgb, heightFrac);
                // Tall grass shades its own roots; short grass does not.
                half rootShade = lerp(lerp(1.0, _RootDarken, smoothstep(0.5, 0.85, state.r)), 1.0, heightFrac);
                albedo *= rootShade;
                albedo *= lerp(1.0, _GrassMownTint.rgb, GkMown(state.r));

                // Wet grass reads deeper and more saturated (luma-preserving
                // push away from grey, on top of the darkening above).
                half luma = dot(albedo, half3(0.299, 0.587, 0.114));
                albedo = max(lerp(luma.xxx, albedo, 1.0 + _WetSaturation * wet), 0.0);

                // Dry tint, soft ramp below the dry threshold.
                half dry = 1.0 - smoothstep(_DryThreshold * 0.5, _DryThreshold, moisture);
                albedo = lerp(albedo, _MoistureDryColor.rgb, dry * 0.7);

                // Direct albedo stripe term (F0.7 contrast polish): grass bent
                // away from the viewer reads lighter, toward reads darker —
                // controllable independently of the specular response.
                float2 viewXz = viewDirWS.xz / max(length(viewDirWS.xz), 1e-4);
                albedo *= 1.0 + _StripeAlbedoGain * dot(bendDir, viewXz);

                half3 color = albedo * lighting;
                if (_GkWeather.x > 0.001)
                {
                    color = GkRainFilm(color, normalWS, viewDirWS);
                    // A drop on some of the tips.
                    color += _GkSkyHorizon.rgb * (step(0.93, hTone) * heightFrac * 0.12 * _GkWeather.x);
                }

                // Line overlays (M.3.5). Paint is looked up where the view
                // ray through this vertex meets the ground, not at the blade
                // root: at grazing angles a blade hides far more ground than
                // the 12 cm line it may be rooted in, so root lookup leaves
                // lines speckled. This way a blade takes the paint of the
                // ground it covers on screen and lines stay solid, matching
                // the far band where the ground itself draws them. Close up
                // the projection is a few cm and converges to the root.
                float3 cameraWS = _WorldSpaceCameraPos;
                float rayT = positionWS.y / max(cameraWS.y - positionWS.y, 0.05);
                float2 coveredXz = positionWS.xz + (positionWS.xz - cameraWS.xz) * rayT;
                float2 overlayUv = lerp(rootXz, coveredXz, _PaintViewProjection)
                    * _PitchUvTransform.zw + _PitchUvTransform.xy;

                // Distance mip: the vertex stage has no derivatives, so pick
                // the RT_Paint level from the ground footprint of one pixel
                // at this point (geometric mean of its across-view and
                // along-view extent). Far lines average to a continuous
                // faint band instead of scattered fully-white blades.
                float viewDist = distance(cameraWS, positionWS);
                float pixelAngle = 2.0 / (abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y);
                float acrossM = viewDist * pixelAngle;
                float alongM = acrossM * viewDist / max(cameraWS.y, 0.05);
                float paintLod = max(log2(sqrt(acrossM * alongM) / _PaintTexelM) + _PaintBladeMipBias, 0.0);
                half paint = SAMPLE_TEXTURE2D_LOD(_PaintRt, sampler_PaintRt, overlayUv, paintLod).r;

                // Ghost guide first, so paint covers it; it fades out where
                // the line is already painted (remaining work stays visible).
                if (_LineGuideStrength > 0.001)
                {
                    // Offset field -> distance to the ideal line. Blades are
                    // sparse, so they use a wider band (w) than the ground's
                    // thin string — still narrower than a painted line.
                    float2 guideOffset = (SAMPLE_TEXTURE2D_LOD(_LineGuideTex, sampler_LineGuideTex, overlayUv, 0).rg
                        * 2.0 - 1.0) * _LineGuideParams.x;
                    half guide = saturate((_LineGuideParams.w - length(guideOffset)) / _LineGuideParams.z);
                    color = lerp(color, _LineGuideColor.rgb,
                        guide * _LineGuideStrength * (1.0 - smoothstep(0.0, 0.5, paint)));
                }

                // Same white + light model as the PitchGround paint overlay
                // so the blade/ground band transition stays coherent.
                half3 paintLit = GkPaintLit(mainLight.color, diffuse, shadow, ambient) * rootShade;
                if (paint > 0.02 && _GkWetPaint.z > 0.0)
                {
                    paintLit = GkWetPaintLook(paintLit, GkPaintWetness(overlayUv), coveredXz, float3(0.0, 1.0, 0.0),
                        viewDirWS, halfDir, mainLight.color * shadow, ambient);
                }
                color = lerp(color, paintLit, paint * _PaintBladeStrength);

                // Pitch view and hose ring (M.10b): like the paint, a blade
                // shows the ground it covers on screen. Off = two compares.
                if (_GkView.y > 0.001)
                {
                    float2 viewUv = coveredXz * _PitchUvTransform.zw + _PitchUvTransform.xy;
                    half4 viewState = SAMPLE_TEXTURE2D_LOD(_GrassStateRt, sampler_GrassStateRt, viewUv, 0);
                    half viewPaint = SAMPLE_TEXTURE2D_LOD(_PaintRt, sampler_PaintRt, viewUv, paintLod).r;
                    float guideDist = 1.0;
                    if (_GkView.x > 0.5 && _GkView.x < 1.5)
                    {
                        guideDist = length(SAMPLE_TEXTURE2D_LOD(_LineGuideTex, sampler_LineGuideTex, viewUv, 0).rg
                            * 2.0 - 1.0) * _LineGuideParams.x;
                    }
                    color = GkPitchView(color, coveredXz, viewUv, viewState, viewPaint, guideDist, viewDist);
                }
                if (_GkHoseRing.w > 0.001)
                {
                    color = GkHoseRing(color, coveredXz, viewDist);
                }

                output.color = color * GkContact(positionWS.xz);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 color = input.color;
            #if defined(_SCREEN_SPACE_OCCLUSION)
                // Contact darkening from props and tools; the prepass holds the
                // ground, not the blades.
                color *= SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
            #endif
                color = MixFog(color, input.fog);
                if (_LodTintOn > 0.5)
                {
                    color = lerp(color, _LodTintColor.rgb, 0.6);
                }
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
