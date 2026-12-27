// Smoke and gas particles lit by the lights' colour only (DamageSmoke_MAT: SparksEffect and the welder;
// FireExtinguisherEffect_MAT: the fire extinguisher; GasPocket_MAT: gas pockets on the asteroids).
// There is no normal and no N.L. Colour: _MainTex x vertex colour x _Color, times the light reaching
// it, plus _UnlitColor. Alpha: _MainTex alpha x _Color alpha x vertex alpha, faded where the
// particle is close to the scene behind or in front of it: min(|scene depth - particle depth| /
// _Float0, 1). Alpha blended.
//
// Rebuilt for URP from the Amplify original's two passes (custom lighting), merged into one
// forward-only pass:
//  * FORWARDBASE (alpha blended): colour x the main directional light (no shadow) + _UnlitColor.
//  * FORWARDADD (additive, once per further pixel light): colour x that light's colour and
//    attenuation + _UnlitColor, premultiplied by the same alpha. Under SrcAlpha / OneMinusSrcAlpha
//    blending that is the same as adding it to the colour here, so every additional light (Forward+ /
//    Deferred+ cluster loop, or the Forward per-object list) adds its light and _UnlitColor once more,
//    as each FORWARDADD pass did. Built-in counted the lights per object, the cluster loop counts the
//    lights whose range reaches the pixel's cluster, so _UnlitColor can step where a light's range ends.
//    Light attenuation is URP's (inverse square with a smooth range window, spot cone, cookies),
//    not the built-in pipeline's falloff texture, so point and spot lights fade differently.
// No fog (the original had no fog variants). ZWrite Off, ColorMask RGB, Transparent queue, batching
// disabled and no shadow casting, as the original.
//
// Depth texture: the fade reads _CameraDepthTexture, as the original did. MainRenderer and
// OverlayRenderer copy it after the transparent pass (Copy Depth Mode "After Transparents"), so this
// transparent pass reads whatever an earlier camera or frame left bound, not its own camera's
// depth. Only MainRendererWithAmbientOcclusion (SSAO requests depth after the G-buffer) has the
// right depth here. To fix it everywhere, set Copy Depth Mode to "After Opaques" on MainRenderer
// and OverlayRenderer, or add a renderer feature that calls
// ConfigureInput(ScriptableRenderPassInput.Depth). Built-in deferred had the depth before
// transparent objects drew.
//
// Cameras: the smoke, sparks and asteroid gas are on world layers, so MainCamera (Deferred+) draws
// them in its transparent step (queue 3000, the materials don't override it), as vanilla's deferred
// MainCamera did in its forward transparent pass. A tool held in first person is on the FirstPerson
// layer, so NearCamera (Forward+) draws its particles, as vanilla's forward NearCamera did.
Shader "ParticleLitShader"
{
    Properties
    {
        [HideInInspector] __dirty ("", Float) = 1
        _MainTex ("MainTex", 2D) = "white" {}
        _Color ("Color", Color) = (0, 0, 0, 0)
        _Float0 ("Float 0", Float) = 0
        _UnlitColor ("UnlitColor", Color) = (0, 0, 0, 0)
        [HideInInspector] _texcoord ("", 2D) = "white" {}
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "DisableBatching" = "True"
            "ForceNoShadowCasting" = "True"
            "IsEmissive" = "true"
        }

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ParticleLitVertex
            #pragma fragment ParticleLitFragment

            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float __dirty;
                float4 _MainTex_ST;
                float4 _Color;
                float _Float0;
                float4 _UnlitColor;
                float4 _texcoord_ST;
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
                float3 positionWS : TEXCOORD1;
                float4 color : COLOR;
            };

            Varyings ParticleLitVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _texcoord);
                output.color = input.color;
                return output;
            }

            // The colour of every light reaching the particle, and how many additional lights there are
            // (each added _UnlitColor once more in the original).
            float3 GetLightColor(Varyings input, out float additionalLights)
            {
                Light mainLight = GetMainLight();
                float3 lightColor = mainLight.color * mainLight.distanceAttenuation;
                additionalLights = 0.0;

            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                uint meshRenderingLayers = GetMeshRenderingLayer();

            #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    Light light = GetAdditionalLight(lightIndex, input.positionWS);
                #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
                #endif
                    {
                        lightColor += light.color * light.distanceAttenuation;
                        additionalLights += 1.0;
                    }
                }
            #endif

                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, input.positionWS);
                #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
                #endif
                    {
                        lightColor += light.color * light.distanceAttenuation;
                        additionalLights += 1.0;
                    }
                LIGHT_LOOP_END
            #endif

                return lightColor;
            }

            float4 ParticleLitFragment(Varyings input) : SV_Target
            {
                float4 texel = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TRANSFORM_TEX(input.uv, _MainTex));
                float3 albedo = texel.rgb * input.color.rgb * _Color.rgb;

                // Fade where the particle is near the scene, on either side of it.
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float particleDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float fade = min(abs((sceneDepth - particleDepth) / _Float0), 1.0);

                float additionalLights;
                float3 lightColor = GetLightColor(input, additionalLights);
                float3 color = albedo * lightColor + _UnlitColor.rgb * (1.0 + additionalLights);
                float alpha = texel.a * _Color.a * input.color.a * fade;
                return float4(color, alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
