// Heat-haze distortion for explosion particles (ExplosionDistort, ShipExplosionDistort: grenades,
// the deployable turret and ships or modules being destroyed). Each particle redraws the scene
// behind it, shifted by a normal map: red x alpha and green, remapped to -1..1, give the offset in
// screen pixels, scaled by _BumpAmt and the particle's vertex alpha and divided by its distance from
// the camera. Where the offset is small (|x + y| below 0.014) the pixel is discarded, and the alpha
// ramps up over the next 0.04 so the edge of the haze fades out.
//
// Rebuilt for URP from KriptoFX's original, which read the screen through a GrabPass. URP reads the
// camera's opaque texture instead, so the camera that draws this (MainCamera) needs Opaque Texture
// enabled, with Downsampling None to match the full-resolution GrabPass. Transparent objects drawn
// before this aren't in that texture, so they don't show through the haze as they did in the original.
// The original multiplied the alpha by the grab texture's alpha; that is 1 here, as it was for the
// original's opaque scene (and as URP's default HDR format, which has no alpha, returns).
//
// SOFTPARTICLES_ON is the built-in pipeline's global keyword, which Unity set from
// QualitySettings.softParticles (on in the original's Beautiful and Fantastic levels). It fades the
// distortion out where a particle meets geometry, over 1 / _InvFade metres. URP never sets it, so a
// script has to (Shader.SetKeyword(GlobalKeyword.Create("SOFTPARTICLES_ON"), QualitySettings.softParticles)).
// It reads the camera depth texture.
//
// Forward-only, alpha-blended, no depth write, drawn on both sides and without fog, like the original.
Shader "KriptoFX/RFX4/DistortionParticles"
{
    Properties
    {
        _BumpTex ("Normalmap (RG) & Alpha (A)", 2D) = "black" {}
        _BumpAmt ("Distortion", Float) = 10
        _InvFade ("Soft Particles Factor", Float) = 0.5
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
            Name "BASE"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DistortionVertex
            #pragma fragment DistortionFragment
            #pragma multi_compile _ SOFTPARTICLES_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #if defined(SOFTPARTICLES_ON)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #endif

            CBUFFER_START(UnityPerMaterial)
                float4 _BumpTex_ST;
                float _BumpAmt;
                float _InvFade;
            CBUFFER_END

            TEXTURE2D(_BumpTex);    SAMPLER(sampler_BumpTex);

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
                // x: clip w / distance to the camera, y: clip w. The pixel stage divides x by y, so the
                // offset shrinks with distance, interpolated as in the original.
                float2 distanceScale : TEXCOORD1;
                #if defined(SOFTPARTICLES_ON)
                    float eyeDepth : TEXCOORD2;
                #endif
                float4 color : COLOR;
            };

            Varyings DistortionVertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);

                float cameraDistance = distance(GetCameraPositionWS(), positionWS);
                output.distanceScale = float2(output.positionCS.w / cameraDistance, output.positionCS.w);
                #if defined(SOFTPARTICLES_ON)
                    output.eyeDepth = -TransformWorldToView(positionWS).z;
                #endif

                output.uv = TRANSFORM_TEX(input.uv, _BumpTex);
                output.color = input.color;
                return output;
            }

            float4 DistortionFragment(Varyings input) : SV_Target
            {
                float4 bump = SAMPLE_TEXTURE2D(_BumpTex, sampler_BumpTex, input.uv);
                float2 offset = float2(bump.r * bump.a, bump.g) * 2.0 - 1.0;

                // Fade in from |x + y| = 0.01 to 0.05, discarding below 0.014.
                float edge = (abs(offset.x + offset.y) - 0.01) * 25.0;
                clip(edge - 0.1);

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);

                float strength = input.color.a;
                #if defined(SOFTPARTICLES_ON)
                    if (_InvFade >= 0.001)
                    {
                        float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                        strength *= saturate((sceneDepth - input.eyeDepth) * _InvFade);
                    }
                #endif

                // The offset is in screen pixels, as the original's _GrabTexture_TexelSize gave it.
                float2 pixelSize = GetScaledScreenParams().zw - 1.0;
                offset *= _BumpAmt * pixelSize * strength;
                screenUV += offset * input.distanceScale.x / input.distanceScale.y;

                float3 sceneColor = SampleSceneColor(screenUV);
                return float4(sceneColor, saturate(edge));
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
