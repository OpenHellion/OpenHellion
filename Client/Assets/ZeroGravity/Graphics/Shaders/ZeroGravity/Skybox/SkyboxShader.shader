// The space background (SkyboxMat): the Milky Way cubemap, dimmed by _node_5129.
//  * The cubemap is read along the view direction reflected by the mesh normal. Unity's sky mesh has no
//    normals, so every vertex gets the default (0, 0, 1) and the sky comes out mirrored along Z. That
//    is how the original looked, so don't "fix" it by sampling the plain view direction.
//  * _node_390 could make the stars twinkle: two copies of it scroll in opposite directions, and their
//    difference scales the brightness. SkyboxMat has no texture there, so the default white cancels
//    out and leaves a constant 0.5.
//
// Rebuilt for URP from the Shader Forge shader of the same name. The property names are the original
// ones, because the materials store their values under them. Two things are left out on purpose:
//  * _TimeEditor, the Shader Forge editor's time offset. It isn't a property and was 0 in the game.
//  * The shadow caster that the original borrowed from Fallback "Diffuse", and the depth passes URP uses
//    for opaque objects.
Shader "ZeroGravity/Skybox/SkyboxShader"
{
    Properties
    {
        _node_3136 ("Sky Cubemap", Cube) = "_Skybox" {}
        _node_5129 ("Brightness", Range(0, 1)) = 0
        _node_390 ("Twinkle Noise", 2D) = "white" {}
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
        }
        LOD 100

        Pass
        {
            Name "Skybox"
            // No LightMode: Unity skips a pass with a URP LightMode when it draws the sky.

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex SkyboxVertex
            #pragma fragment SkyboxFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURECUBE(_node_3136);
            SAMPLER(sampler_node_3136);
            TEXTURE2D(_node_390);
            SAMPLER(sampler_node_390);

            CBUFFER_START(UnityPerMaterial)
                float4 _node_390_ST;
                float _node_5129;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings SkyboxVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            float4 SkyboxFragment(Varyings input) : SV_Target
            {
                float3 viewRayWS = normalize(input.positionWS - _WorldSpaceCameraPos);
                float3 sky = SAMPLE_TEXTURECUBE(_node_3136, sampler_node_3136, reflect(viewRayWS, input.normalWS)).rgb;

                float2 slowNoiseUV = TRANSFORM_TEX((input.uv + _Time.y * 0.005), _node_390);
                float2 fastNoiseUV = TRANSFORM_TEX((input.uv - _Time.y * 0.01), _node_390);
                float slowNoise = SAMPLE_TEXTURE2D(_node_390, sampler_node_390, slowNoiseUV).r;
                float fastNoise = SAMPLE_TEXTURE2D(_node_390, sampler_node_390, fastNoiseUV).g;
                float twinkle = (slowNoise - fastNoise) * 0.5 + 0.5;

                return float4(sky * _node_5129 * twinkle, 1.0);
            }
            ENDHLSL
        }
    }
}
