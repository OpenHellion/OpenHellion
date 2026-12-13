// Opaque core of the Hellion star proxy (HellionMat on Hellion.prefab and HellionMap.prefab).
// _MainTex is shimmered by a noise texture that scrolls vertically at _Speed (in _Time.x units): the
// noise's red and green, centred on 0, push the UV by up to _DispAmount / 2. The colour is that texel
// * _Emission plus a rim, (1 - N.V) ^ _RimPower (at most 1) * _RimColor * _RimAmount, all times the
// vertex colour. Unlit.
//
// Rebuilt for URP from the original's single unlit pass, as a forward-only pass in the Geometry
// queue. The original had no ShadowCaster (no Fallback), so this has none either. DepthOnly and
// DepthNormalsOnly are URP's depth prepasses for opaque objects.
//
// Cameras: CelestialBody.CreateSunSpaceGameObject puts the star on the Sun layer, so SunCamera
// (Deferred+) draws it in its forward-only opaque step, after the G-buffer, as vanilla's deferred
// SunCamera drew this forward-only shader after its deferred lighting. On the map,
// MapObjectCelestial.CreateVisual puts HellionMap on the Map layer: MapCameraFar (Deferred+) or
// MapCamera (Forward+ overlay). Queue and material are as in the project (queue -1, the shader's).
Shader "ZeroGravity/Effects/SunShaderOpaque"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _NoiseTex ("Noise", 2D) = "black" {}
        _DispAmount ("Displacement", Float) = 0
        _Emission ("Emission", Float) = 1
        _Speed ("Speed", Float) = 1
        _RimColor ("Rim Color", Color) = (0, 0, 0, 0)
        _RimAmount ("Rim Amount", Float) = 1
        _RimPower ("Rim Power", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "IgnoreProjector" = "True"
        }
        LOD 100

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);
        TEXTURE2D(_NoiseTex);
        SAMPLER(sampler_NoiseTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _NoiseTex_ST;
            float4 _RimColor;
            float _DispAmount;
            float _Emission;
            float _Speed;
            float _RimAmount;
            float _RimPower;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 color : COLOR;
            float2 uv : TEXCOORD0;
            float2 noiseUV : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float2 noiseUV : TEXCOORD1;
            float3 normalWS : TEXCOORD2;
            float3 positionWS : TEXCOORD3;
            float4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        Varyings SunVertex(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);

            output.positionWS = mul(UNITY_MATRIX_M, input.positionOS).xyz;
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uv = TRANSFORM_TEX(input.uv, _MainTex);
            output.noiseUV = TRANSFORM_TEX(input.noiseUV, _NoiseTex);
            output.color = input.color;
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "SunOpaque"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SunVertex
            #pragma fragment SunFragment
            #pragma multi_compile_instancing

            float4 SunFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 viewDirectionWS = normalize(_WorldSpaceCameraPos - input.positionWS);
                float rim = min(pow(1.0 - dot(viewDirectionWS, input.normalWS), _RimPower), 1.0);
                float3 rimColor = rim * _RimColor.rgb * _RimAmount;

                float2 noiseUV = input.noiseUV + float2(0.0, _Time.x * _Speed);
                float2 displacement = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUV).rg - 0.5;
                float4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + displacement * _DispAmount);

                color = color * _Emission + float4(rimColor, 0.0);
                color.a = saturate(color.a);
                return color * input.color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SunVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            half DepthOnlyFragment(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // The depth-normals pass of forward-only shaders: the forward renderer draws it as
        // DepthNormals, and Deferred+ uses it to add this surface's normals to the G-buffer.
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }

            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SunVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing

            void DepthNormalsFragment(
                Varyings input
                , out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                float3 normalWS = normalize(input.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                outNormalWS = half4(PackFloat2To888(saturate(octNormalWS * 0.5 + 0.5)), 0.0);
            #else
                outNormalWS = half4(normalWS, 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
