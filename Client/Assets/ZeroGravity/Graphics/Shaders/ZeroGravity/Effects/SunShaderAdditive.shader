// Additive glow layers of the Hellion star proxy (HellionFlareMat and HellionRimMat on
// Hellion.prefab and HellionMap.prefab). _MainTex is shimmered by a noise texture that scrolls
// vertically at _Speed (in _Time.x units): the noise's red and green, centred on 0, push the UV by up
// to _DispAmount / 2. The colour is that texel * _Emission * _Tint * vertex colour, faded by a rim
// term: |N.V| ^ _RimPower * _RimAmount, clamped to 0..1, so it is brightest where the surface faces
// the camera (or faces directly away; the pass draws both sides).
//
// Rebuilt for URP from the original's single unlit pass. It is forward-only, additive, Cull Off,
// ZWrite Off, in the Transparent queue, as the original.
//
// Cameras: CelestialBody.CreateSunSpaceGameObject puts the star on the Sun layer, so SunCamera
// (Deferred+, base of the SunCamera -> PlanetsCamera stack) draws it in its transparent step, after
// the opaque SunShaderOpaque core. On the map, MapObjectCelestial.CreateVisual puts HellionMap on the
// Map layer: MapCameraFar (Deferred+) or MapCamera (Forward+ overlay). Vanilla's SunCamera and map
// cameras were deferred and drew it in the same step. Queue and material are as in the project
// (queue -1, the shader's).
Shader "ZeroGravity/Effects/SunShaderAdditive"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _NoiseTex ("Noise", 2D) = "black" {}
        _DispAmount ("Displacement", Float) = 0
        _Emission ("Emission", Float) = 1
        _Speed ("Speed", Float) = 1
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _RimAmount ("Rim Amount", Float) = 1
        _RimPower ("Rim Power", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Transparent"
        }
        LOD 100

        Pass
        {
            Name "SunAdditive"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SunVertex
            #pragma fragment SunFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                float4 _Tint;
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
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 noiseUV : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                float4 color : COLOR;
            };

            Varyings SunVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = mul(UNITY_MATRIX_M, input.positionOS).xyz;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.noiseUV = TRANSFORM_TEX(input.noiseUV, _NoiseTex);
                output.color = input.color;
                return output;
            }

            float4 SunFragment(Varyings input) : SV_Target
            {
                float2 noiseUV = input.noiseUV + float2(0.0, _Time.x * _Speed);
                float2 displacement = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUV).rg - 0.5;
                float4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + displacement * _DispAmount);

                color = color * _Emission * _Tint;
                color.a = saturate(color.a);
                color *= input.color;

                float3 viewDirectionWS = normalize(_WorldSpaceCameraPos - input.positionWS);
                float rim = saturate(pow(abs(dot(viewDirectionWS, input.normalWS)), _RimPower) * _RimAmount);
                return color * float4(rim, rim, rim, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
