// Depth / depth-normals passes for the flat grounds (PitchGround, StadiumGround).
#ifndef GREENKEEPER_GROUND_DEPTH_PASS_INCLUDED
#define GREENKEEPER_GROUND_DEPTH_PASS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

#ifdef GK_CLIP_PITCH
float4 _StadiumPlayHalf; // xy: play-area half size, z: margin, w: boundary to fence
#endif

struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
};

DepthVaryings DepthVert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
{
    DepthVaryings output;
    output.positionWS = TransformObjectToWorld(positionOS);
    output.positionCS = TransformWorldToHClip(output.positionWS);
    output.normalWS = TransformObjectToWorldNormal(normalOS);
    return output;
}

void ClipPitch(float3 positionWS)
{
#ifdef GK_CLIP_PITCH
    float2 outside = abs(positionWS.xz) - (_StadiumPlayHalf.xy - _StadiumPlayHalf.z);
    clip(max(outside.x, outside.y));
#endif
}

half4 DepthFrag(DepthVaryings input) : SV_Target
{
    ClipPitch(input.positionWS);
    return input.positionCS.z;
}

half4 DepthNormalsFrag(DepthVaryings input) : SV_Target
{
    ClipPitch(input.positionWS);
    return half4(normalize(input.normalWS), 0.0);
}

#endif
