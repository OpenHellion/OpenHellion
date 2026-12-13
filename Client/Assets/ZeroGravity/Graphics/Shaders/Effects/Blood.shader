// Blood splatter particles (Left, Right and their _0/_1 copies, on the Blood5 and Blood6 effects in
// Resources/Effects/defaultbloodeffects). Darkens what is behind it: the texture, tinted by the
// particle's vertex colour and _TintColor and scaled by 4, is multiplied into the screen
// (Blend DstColor Zero). Its alpha x 2/3 decides how much: the screen is unchanged where the alpha is 0.
//
// Rebuilt for URP from the original's single unlit pass. It is forward-only, multiplicative, drawn on
// both sides, doesn't write depth and has no fog, like the original.
//
// SOFTPARTICLES_ON is the built-in pipeline's global keyword, which Unity set from
// QualitySettings.softParticles. It fades a particle out where it meets geometry, over
// 1 / _InvFade metres, by reading the camera depth texture. URP never sets it, so a script has to
// (Shader.SetKeyword(GlobalKeyword.Create("SOFTPARTICLES_ON"), QualitySettings.softParticles)), as
// for KriptoFX/RFX4/DistortionParticles.
//
// Depth texture: MainRenderer and OverlayRenderer copy _CameraDepthTexture after the transparent
// pass (Copy Depth Mode "After Transparents"), so this transparent pass reads whatever an earlier
// camera or frame left bound, not its own camera's depth. Only MainRendererWithAmbientOcclusion
// (SSAO requests depth after the G-buffer) has the right depth here. To fix it everywhere, set
// Copy Depth Mode to "After Opaques" on MainRenderer, or add a renderer feature that calls
// ConfigureInput(ScriptableRenderPassInput.Depth). Built-in deferred had the depth before
// transparent objects drew.
//
// Cameras: the blood effects are spawned in the world, so MainCamera (Deferred+) draws them in its
// transparent step (queue 3000, the materials don't override it), as vanilla's deferred MainCamera
// did in its forward transparent pass.
Shader "Effects/Blood"
{
    Properties
    {
        _TintColor ("Tint Color", Color) = (0.5, 0.5, 0.5, 0.5)
        _MainTex ("Particle Texture", 2D) = "white" {}
        _InvFade ("Soft Particles Factor", Range(0.01, 3)) = 1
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
            Name "Blood"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend DstColor Zero
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex BloodVertex
            #pragma fragment BloodFragment
            #pragma multi_compile _ SOFTPARTICLES_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(SOFTPARTICLES_ON)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #endif

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _TintColor;
                float4 _MainTex_ST;
                float _InvFade;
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
                #if defined(SOFTPARTICLES_ON)
                    float eyeDepth : TEXCOORD1;
                #endif
            };

            Varyings BloodVertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.color = input.color;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                #if defined(SOFTPARTICLES_ON)
                    output.eyeDepth = -TransformWorldToView(positionWS).z;
                #endif
                return output;
            }

            float4 BloodFragment(Varyings input) : SV_Target
            {
                float4 vertexColor = input.color;
                #if defined(SOFTPARTICLES_ON)
                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                    vertexColor.a *= saturate((sceneDepth - input.eyeDepth) * _InvFade);
                #endif

                float4 blood = vertexColor * _TintColor * 4.0 * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);

                // Multiplied into the screen: white (no change) where transparent, the blood's colour where opaque.
                float coverage = blood.a * 0.666667;
                return float4(saturate(blood.rgb * coverage + (1.0 - coverage)), 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
