// Floating dust motes around the player (Dust.mat, on the Dust Particles system of
// FirstPersonCharacter.prefab), lit by the lights' colour only: there is no normal and no N.L.
// _Spec is the mote's texture. Colour: _Spec.rgb * particle colour * the light reaching it; alpha:
// _Spec's luminance (0.3, 0.59, 0.11) * particle alpha. Alpha blended.
//
// Rebuilt for URP from the Shader Forge original's two passes, merged into one forward-only pass:
//  * FORWARDBASE (alpha blended): the main directional light's colour (_LightColor0), with no
//    shadow or cookie. URP's main light colour.
//  * FORWARDADD (additive, once per further pixel light): the same colour term times that light's
//    colour and attenuation, premultiplied by the alpha. Under SrcAlpha / OneMinusSrcAlpha blending
//    that is the same as adding the light to the colour here, so every additional light (Forward+ /
//    Deferred+ cluster loop, or the Forward per-object list) is added to the main light's colour.
//    Light attenuation is URP's (inverse square with a smooth range window, spot cone, cookies),
//    not the built-in pipeline's falloff texture, so point and spot lights fade differently.
// No fog (the original had no fog variants). ZWrite Off, Transparent queue, as the original.
//
// The original took a ShadowCaster from its Fallback "Diffuse"; this has none. Its renderer has
// Cast Shadows off, so no shadow is lost.
//
// Cameras: the Dust Particles object is on the Player layer, one of MainCamera's world layers, so
// MainCamera (Deferred+) draws it in its transparent step (Dust.mat sets queue 3000), as vanilla's
// deferred MainCamera did in its forward transparent pass.
Shader "ZeroGravity/Effects/DustShader"
{
    Properties
    {
        _Spec ("Spec", 2D) = "white" {}
        [HideInInspector] _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.5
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
            Name "Dust"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DustVertex
            #pragma fragment DustFragment

            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _VOLUMETRIC_FOG

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include_with_pragmas "Assets/OpenHellion/Graphics/Shaders/OpenHellion/ExposureAndFog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Spec);
            SAMPLER(sampler_Spec);

            CBUFFER_START(UnityPerMaterial)
                float4 _Spec_ST;
                float _Cutoff;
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

            Varyings DustVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            // Colour and attenuation of every light reaching the mote: the main directional light as is,
            // the rest with their distance, cone and cookie attenuation.
            float3 GetLightColor(Varyings input)
            {
                Light mainLight = GetMainLight();
                float3 lightColor = mainLight.color * ComputeMainLightFogAttenuation(input.positionWS, mainLight.direction);

            #if defined(_ADDITIONAL_LIGHTS) || USE_CLUSTER_LIGHT_LOOP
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
                        lightColor += light.color * light.distanceAttenuation;
                }
            #endif

                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, input.positionWS);
                #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
                #endif
                        lightColor += light.color * light.distanceAttenuation;
                LIGHT_LOOP_END
            #endif

                return lightColor;
            }

            float4 DustFragment(Varyings input) : SV_Target
            {
                float3 mote = SAMPLE_TEXTURE2D(_Spec, sampler_Spec, TRANSFORM_TEX(input.uv, _Spec)).rgb;

                float alpha = dot(mote, float3(0.3, 0.59, 0.11)) * input.color.a;
                float3 color = mote * GetLightColor(input) * input.color.rgb;
                return float4(ApplyExposureAndFog(color, alpha, FOG_BLEND_ALPHA, input.positionCS), alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
