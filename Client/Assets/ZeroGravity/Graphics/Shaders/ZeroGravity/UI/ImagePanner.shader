// UI image whose texture scrolls: the UV moves by -(_HorizontalSpeed, _VerticalSpeed) per second
// (PanningHorizontal, in WorldScene). _MainTex's tiling and offset are not used. The tint _Color is
// applied twice, once with the vertex colour and once more in the fragment, as in the original.
// Otherwise it is the UI default shader of the original's Unity version: the RectMask2D clip
// rectangle, the mask stencil, and the UNITY_UI_ALPHACLIP toggle (discards alpha below 0.001).
//
// Rebuilt for URP from the original's single pass, named "Default" as Unity's UI shaders are.
// It is forward-only, so cameras draw it for world-space and camera-space canvases in their
// transparent step; screen-space overlay canvases are drawn by UGUI after the cameras, as in vanilla.
Shader "ZeroGravity/UI/ImagePanner"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
        _HorizontalSpeed ("HorizontalSpeed", Float) = 0
        _VerticalSpeed ("VerticalSpeed", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Pass
        {
            Name "Default"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Stencil
            {
                Ref [_Stencil]
                Comp [_StencilComp]
                Pass [_StencilOp]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
            }

            Cull Off
            ZWrite Off
            ZTest [unity_GUIZTestMode]
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask [_ColorMask]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex UIVertex
            #pragma fragment ImagePannerFragment
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float4 _ClipRect;   // set by RectMask2D
                float _HorizontalSpeed;
                float _VerticalSpeed;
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
                float4 positionOS : TEXCOORD1;  // the canvas position, for the clip rectangle
            };

            // 1 inside the RectMask2D rectangle, 0 outside (UnityGet2DClipping).
            float GetClipRectMask(float2 position)
            {
                float2 inside = step(_ClipRect.xy, position) * step(position, _ClipRect.zw);
                return inside.x * inside.y;
            }

            Varyings UIVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color * _Color;
                output.uv = input.uv;
                output.positionOS = input.positionOS;
                return output;
            }

            float4 ImagePannerFragment(Varyings input) : SV_Target
            {
                float2 uv = input.uv - _Time.y * float2(_HorizontalSpeed, _VerticalSpeed);

                float4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                color *= input.color;
                color *= _Color;
                color.a *= GetClipRectMask(input.positionOS.xy);

            #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
            #endif
                return color;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
