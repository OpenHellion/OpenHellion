// Pulsing camera-facing billboard drawn over everything: the highlighted attach points on ships and
// stations (HiglightedAttachPointsMaterial, on HighlightSlot.prefab and in the ship scenes). The
// mesh is placed around the object's origin in view space, sized by the object's X and Y scale, so
// it always faces the camera; the texture is shown turned half a turn.
//
// A sine wave runs along the billboard's distance from the camera (as a fraction of the far plane)
// and along time: phase = (1 - distance) * _depthMultiplier + _timeMultiplier * time. Raised to
// _depthPower, it grows the billboard by up to _scaleMultiplier and brightens it by up to
// _glowMultiplier. Colour is the texture * _Brightness * _Tint, alpha the texture's * _Tint.a.
//
// Rebuilt for URP from the original's single unlit pass. It is forward-only, alpha blended, in the
// Overlay queue with ZTest Always and ZWrite Off, as the original.
//
// Cameras: the objects are on world layers, so MainCamera (Deferred+) draws it in its transparent
// step, after every transparent queue, over the scene, as vanilla's deferred MainCamera did. Queue
// and material are as in the project (queue -1, the shader's).
Shader "ZeroGravity/Effects/BilboardShaderOverlay"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Brightness ("Brightness", Float) = 1
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _depthMultiplier ("Depth Multiplier", Float) = 5000
        _timeMultiplier ("Time Multiplier", Float) = 1
        _depthPower ("Depth Power", Float) = 1
        _scaleMultiplier ("Scale Multiplier", Float) = 1
        _glowMultiplier ("Glow Multiplier", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Overlay"
            "IgnoreProjector" = "True"
            "DisableBatching" = "True"
        }

        Pass
        {
            Name "BillboardOverlay"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZTest Always
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex BillboardVertex
            #pragma fragment BillboardFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include_with_pragmas "Assets/OpenHellion/Graphics/Shaders/OpenHellion/ExposureAndFog.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Tint;
                float _Brightness;
                float _depthMultiplier;
                float _timeMultiplier;
                float _depthPower;
                float _scaleMultiplier;
                float _glowMultiplier;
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
                float depth01 : TEXCOORD1; // distance from the camera, as a fraction of the far plane
            };

            // 0..1 wave along the distance from the camera and along time, raised to _depthPower.
            float GetPulse(float depth01)
            {
                float phase = (1.0 - depth01) * _depthMultiplier + _timeMultiplier * _Time.y;
                return pow((sin(phase) + 1.0) * 0.5, _depthPower);
            }

            // View-space position of a vertex around the object's origin, scaled by scale.
            // The offset is subtracted, which turns the mesh half a turn compared to its object space.
            float4 GetBillboardPositionVS(float2 positionOS, float4 originVS, float scale)
            {
                float2 objectScale = float2(length(scale * UNITY_MATRIX_M._m00_m10_m20_m30),
                                            length(scale * UNITY_MATRIX_M._m01_m11_m21_m31));
                return originVS - float4(objectScale * positionOS, 0.0, 0.0);
            }

            Varyings BillboardVertex(Attributes input)
            {
                Varyings output;

                float4 originVS = mul(UNITY_MATRIX_V, UNITY_MATRIX_M._m03_m13_m23_m33);

                // The distance comes from the unscaled billboard's vertex.
                float4 unscaledPositionVS = GetBillboardPositionVS(input.positionOS.xy, originVS, 1.0);
                output.depth01 = mul(UNITY_MATRIX_P, unscaledPositionVS).w * _ProjectionParams.w;

                float scale = GetPulse(output.depth01) * _scaleMultiplier + 1.0;
                output.positionCS = mul(UNITY_MATRIX_P, GetBillboardPositionVS(input.positionOS.xy, originVS, scale));

                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            float4 BillboardFragment(Varyings input) : SV_Target
            {
                float4 texel = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, 1.0 - input.uv);
                float glow = GetPulse(input.depth01) * _glowMultiplier + 1.0;

                float3 color = texel.rgb * _Brightness * _Tint.rgb * glow;
                float alpha = texel.a * _Tint.a;
                return float4(ApplyExposureAndFog(color, alpha, FOG_BLEND_ALPHA, input.positionCS), alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
