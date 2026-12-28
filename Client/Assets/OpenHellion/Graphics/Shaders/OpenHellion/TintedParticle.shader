// Particles tinted by _TintColor and the vertex colour, either alpha blended or additive (_DstBlend).
// Replaces the built-in pipeline's Particles/Alpha Blended and Particles/Additive, and draws the same
// pixels. URP's Particles/Unlit can't: it neither doubles the tint nor clamps the doubled alpha.
// Left out: soft particles, which URP never switched on for the built-in shaders.
Shader "OpenHellion/TintedParticle"
{
    Properties
    {
        _MainTex ("Particle Texture", 2D) = "white" {}
        _TintColor ("Tint Color", Color) = (0.5, 0.5, 0.5, 0.5)
        [Enum(Alpha Blended, 10, Additive, 1)] _DstBlend ("Blending", Float) = 10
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
            Name "TintedParticle"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend SrcAlpha [_DstBlend]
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
                float4 _TintColor;
                float _DstBlend;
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
                float4 color = 2.0 * input.color * _TintColor * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float alpha = saturate(color.a);
                float fogBlendMode = _DstBlend == 1.0 ? FOG_BLEND_ADDITIVE : FOG_BLEND_ALPHA;
                return float4(ApplyExposureAndFog(color.rgb, alpha, fogBlendMode, input.positionCS), alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
