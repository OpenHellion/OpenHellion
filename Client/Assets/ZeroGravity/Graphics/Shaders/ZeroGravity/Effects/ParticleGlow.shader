// Round additive glow for spark particles (SparksMat, on the Sparks particles of DrillEffect and
// DrillEffect3rd and in the ship and station scenes). No texture: each particle quad gets a cone
// that is 1 at its centre and 0 at the edge of its UV circle, squared (falloff * falloff), times
// the particle's colour, its alpha and _Multiplier.
//
// Rebuilt for URP from the Shader Forge original's FORWARDBASE pass, which ignored lighting. It is
// forward-only, additive, ZWrite Off and in the Transparent queue, as the original.
//
// The original took a ShadowCaster from its Fallback "Diffuse"; this has none. Every renderer using
// SparksMat has Cast Shadows off, so no shadow is lost.
//
// Cameras: the Sparks objects are on the Default layer, so MainCamera (Deferred+) draws them in its
// transparent step, as vanilla's deferred MainCamera did in its forward transparent pass. Queue and
// material are as in the project (queue -1, the shader's).
Shader "ZeroGravity/Effects/ParticleGlow"
{
    Properties
    {
        _Multiplier ("Multiplier", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }
        LOD 100

        Pass
        {
            Name "ParticleGlow"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend One One
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex GlowVertex
            #pragma fragment GlowFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include_with_pragmas "Assets/OpenHellion/Graphics/Shaders/OpenHellion/ExposureAndFog.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Multiplier;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            Varyings GlowVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float4 GlowFragment(Varyings input) : SV_Target
            {
                float falloff = 1.0 - length(input.uv * 2.0 - 1.0);
                float3 color = max(falloff, 0.0) * (falloff * input.color.rgb);
                color = color * input.color.a * _Multiplier;
                return float4(ApplyExposureAndFog(color, 1.0, FOG_BLEND_ADDITIVE, input.positionCS), 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
