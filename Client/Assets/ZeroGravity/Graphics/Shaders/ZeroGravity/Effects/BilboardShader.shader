// Additive camera-facing billboard: the sun's icon on the navigation map (SunMapMaterial 1 on
// SunMap.prefab). The mesh is placed around the object's origin in view space, sized by the
// object's X and Y scale, so it always faces the camera. The texture is scaled by _Brightness and
// tinted by _Tint; alpha is ignored.
//
// Rebuilt for URP from the original's single unlit pass. It is forward-only, additive, and in the
// Transparent queue, but it writes depth, as the original did (its pass leaves ZWrite on).
//
// Cameras: the map objects are on the Map layer, so MapCameraFar (Deferred+, base) or MapCamera
// (Forward+ overlay) draws it in the transparent step, after the skybox, as vanilla's deferred
// MapCameraFar and MapCamera did. Queue and material are as in the project (queue -1, the shader's).
Shader "ZeroGravity/Effects/BilboardShader"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Brightness ("Brightness", Float) = 1
        _Tint ("Tint", Color) = (1, 1, 1, 1)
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
        }

        Pass
        {
            Name "Billboard"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend One One

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex BillboardVertex
            #pragma fragment BillboardFragment
            #pragma multi_compile_fragment _ _EXPOSURE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareExposureTexture.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Tint;
                float _Brightness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings BillboardVertex(Attributes input)
            {
                Varyings output;

                // The vertex is offset from the object's origin in view space. The offset is
                // subtracted, which turns the mesh half a turn compared to its object space.
                float4 originWS = UNITY_MATRIX_M._m03_m13_m23_m33;
                float2 objectScale = float2(length(UNITY_MATRIX_M._m00_m10_m20_m30), length(UNITY_MATRIX_M._m01_m11_m21_m31));
                float4 positionVS = mul(UNITY_MATRIX_V, originWS) - float4(objectScale * input.positionOS.xy, 0.0, 0.0);
                output.positionCS = mul(UNITY_MATRIX_P, positionVS);

                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            float4 BillboardFragment(Varyings input) : SV_Target
            {
                float3 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
                return float4(ClampExposed(GetPreExposureMultiplier() * color * _Brightness * _Tint.rgb), 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
