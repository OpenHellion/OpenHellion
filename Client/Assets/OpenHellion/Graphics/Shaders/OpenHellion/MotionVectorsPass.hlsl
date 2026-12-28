// Writes how far each pixel of a moving object travelled on screen since the last frame, for temporal
// anti-aliasing and motion blur. Does what URP's Shaders/Utils/ObjectMotionVectors.hlsl does, which can't
// be included here: it names its vertex input Attributes, as these shaders do.
//
// A shader with holes defines CLIP_MOTION_VECTORS(uv0) before including this, and discards the pixels
// that its other passes discard. Otherwise the holes would move what is seen through them.
#ifndef OPENHELLION_MOTION_VECTORS_PASS_INCLUDED
#define OPENHELLION_MOTION_VECTORS_PASS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"

struct MotionVectorsAttributes
{
    float4 positionOS : POSITION;
#if defined(CLIP_MOTION_VECTORS)
    float2 uv0 : TEXCOORD0;
#endif
    float3 previousPositionOS : TEXCOORD4;      // filled in by Unity for skinned meshes only
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct MotionVectorsVaryings
{
    float4 positionCS : SV_POSITION;
    float4 positionCSNoJitter : POSITION_CS_NO_JITTER;
    float4 previousPositionCSNoJitter : PREV_POSITION_CS_NO_JITTER;
#if defined(CLIP_MOTION_VECTORS)
    float2 uv0 : TEXCOORD0;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

MotionVectorsVaryings MotionVectorsVertex(MotionVectorsAttributes input)
{
    MotionVectorsVaryings output = (MotionVectorsVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    bool hasPreviousPosition = unity_MotionVectorsParams.x == 1;
    float4 previousPositionOS = hasPreviousPosition ? float4(input.previousPositionOS, 1.0) : input.positionOS;

    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    output.positionCSNoJitter = mul(_NonJitteredViewProjMatrix, mul(UNITY_MATRIX_M, input.positionOS));
    output.previousPositionCSNoJitter = mul(_PrevViewProjMatrix, mul(UNITY_PREV_MATRIX_M, previousPositionOS));
#if defined(CLIP_MOTION_VECTORS)
    output.uv0 = input.uv0;
#endif
    return output;
}

float4 MotionVectorsFragment(MotionVectorsVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
#if defined(CLIP_MOTION_VECTORS)
    CLIP_MOTION_VECTORS(input.uv0);
#endif
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(input.positionCS);
#endif
    return float4(CalcNdcMotionVectorFromCsPositions(input.positionCSNoJitter, input.previousPositionCSNoJitter), 0.0, 0.0);
}

#endif
