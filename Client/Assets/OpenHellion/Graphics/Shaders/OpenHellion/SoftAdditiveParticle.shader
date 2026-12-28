// Particles that brighten what is behind them less the brighter they are, so overlapping ones don't burn
// out. Replaces the built-in pipeline's Particles/Additive (Soft), and draws the same pixels. URP's
// Particles/Unlit has no such blend mode.
// Left out: soft particles, which URP never switched on for the built-in shaders.
Shader "OpenHellion/SoftAdditiveParticle"
{
    Properties
    {
        _MainTex ("Particle Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "SoftAdditiveParticle"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend One OneMinusSrcColor
            ColorMask RGB
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ParticleVertex
            #pragma fragment ParticleFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include_with_pragmas "Assets/OpenHellion/Graphics/Shaders/OpenHellion/ExposureAndFog.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
            CBUFFER_END

            TEXTURE2D(_MainTex);    SAMPLER(sampler_MainTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            Varyings ParticleVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color;
                return output;
            }

            float4 ParticleFragment(Varyings input) : SV_Target
            {
                float4 color = input.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                // The colour is also the blend factor that darkens the background, so it can't go above 1.
                float3 exposedColor = ApplyExposureAndFog(color.rgb * color.a, color.a, FOG_BLEND_ADDITIVE, input.positionCS);
                return float4(saturate(exposedColor), color.a);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
