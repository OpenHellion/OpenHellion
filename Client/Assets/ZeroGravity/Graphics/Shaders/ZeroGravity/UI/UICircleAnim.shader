// UI spinner whose state is driven by the vertex colour's alpha (Rotate, on the life support, power
// and FTL panels). The alpha (vertex alpha * _Color.a) is not used as opacity; it picks a mode:
//  * within _Buffer of 0.5: the sprite is shown whole and still (idle);
//  * below 0.5 - _Buffer: the sprite turns at 2 rad/s and is shaded by an angular sweep;
//  * above 0.5 + _Buffer: it turns the other way and the sweep is reversed (1 - sweep).
// The sweep is the angle around the sprite's centre (in the turned UV), as 0..1; it scales the
// colour, not the alpha. The output alpha is the sprite's own, clipped by the RectMask2D rectangle.
// Otherwise it is the UI default shader of the original's Unity version: the mask stencil and the
// UNITY_UI_ALPHACLIP toggle (discards alpha below 0.001).
//
// Rebuilt for URP from the original's single pass, named "Default" as Unity's UI shaders are.
// It is forward-only, so cameras draw it for world-space and camera-space canvases in their
// transparent step; screen-space overlay canvases are drawn by UGUI after the cameras, as in vanilla.
Shader "ZeroGravity/UI/UICircleAnim"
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
        _Buffer ("Buffer", Float) = 0.1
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
            #pragma fragment CircleAnimFragment
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float4 _ClipRect;   // set by RectMask2D
                float _Buffer;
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

            float4 CircleAnimFragment(Varyings input) : SV_Target
            {
                float mode = input.color.a;
                bool idle = (0.5 - _Buffer < mode) && (mode < 0.5 + _Buffer);
                bool turnForward = mode < 0.5 - _Buffer;

                // Turn the UV about the sprite's centre.
                float angle = idle ? 0.0 : (turnForward ? 2.0 : -2.0) * _Time.y;
                float s, c;
                sincos(angle, s, c);
                float2 p = input.uv - 0.5;
                float2 turnedUV = float2(dot(p, float2(-s, c)), dot(p, float2(c, s))) + 0.5;
                float2 fromCentre = turnedUV * 2.0 - 1.0;

                // Angle around the centre as 0..2, then the sweep as 0..1.
                float around = atan2(fromCentre.x, fromCentre.y) / PI + 1.0;
                float sweep = turnForward ? around * 0.5 : 1.0 - around * 0.5;
                float3 shade = idle ? 1.0 : sweep;

                float4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * float4(input.color.rgb, 1.0);
                color.rgb *= shade;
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
