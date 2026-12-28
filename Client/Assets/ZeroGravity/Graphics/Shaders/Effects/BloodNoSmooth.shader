// Blood splatter particles without the soft-particle fade (Head, Head_0, Head_1, on the Blood5 and
// Blood6 effects in Resources/Effects/defaultbloodeffects). Darkens what is behind it: the texture,
// tinted by the particle's vertex colour and _TintColor and scaled by 4, is multiplied into the
// screen (Blend DstColor Zero). Its alpha x 2/3 decides how much: the screen is unchanged where the
// alpha is 0.
//
// Rebuilt for URP from the original's single unlit pass. The original declared SOFTPARTICLES_ON, but
// both its variants are the same code and it has no _InvFade, so it never faded; this has no keyword.
// It is forward-only, multiplicative, drawn on both sides, doesn't write depth and has no fog, like
// the original.
//
// Cameras: the blood effects are spawned in the world, so MainCamera (Deferred+) draws them in its
// transparent step (queue 3000, the materials don't override it), as vanilla's deferred MainCamera
// did in its forward transparent pass.
Shader "Effects/BloodNoSmooth"
{
    Properties
    {
        _TintColor ("Tint Color", Color) = (0.5, 0.5, 0.5, 1)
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
        }

        Pass
        {
            Name "BloodNoSmooth"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend DstColor Zero
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex BloodVertex
            #pragma fragment BloodFragment
            #pragma multi_compile_fragment _FOG_ANALYTIC _FOG_VOLUMETRIC

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/VolumetricFog.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _TintColor;
                float4 _MainTex_ST;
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
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings BloodVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            float4 BloodFragment(Varyings input) : SV_Target
            {
                float4 blood = input.color * _TintColor * 4.0 * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);

                // Multiplied into the screen: white (no change) where transparent, the blood's colour where opaque.
                float coverage = blood.a * 0.666667;
                float3 multiplier = saturate(blood.rgb * coverage + (1.0 - coverage));
                const half multiplyBlend = 3.0;
                return float4(MixVolumetricFog(multiplier, 1.0, multiplyBlend, false, input.positionCS), 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
