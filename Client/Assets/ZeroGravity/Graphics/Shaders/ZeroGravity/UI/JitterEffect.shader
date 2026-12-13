// Glitchy hologram look for UI (JitterEffectUIMat, JitterEffectUITextMat, JitterEffectUITextSmallMat
// on the quest and notification indicators). Everything is driven by screen position and by
// t = time * 5 + _Seed:
//  * A jitter value is read from _JitterTexture's red channel at a blocky screen-space coordinate
//    (two grids of _JitterDensity and 1.5 * _JitterDensity cells across _JitterUV, scrolled by t).
//  * The sprite is shifted sideways by (jitter * 2.5 - 0.5) * _JitterStrength. With _RandomJitter,
//    the shift shrinks in short bursts (when sin(t / 2) > 0.7 and _SinTime.w > 0).
//  * The vertex alpha (vertex colour * _Color) fades it in through the jitter pattern: pixels whose
//    jitter is above it vanish, the rest get lerp(jitter, 1, alpha).
//  * Two scanline waves (_InterlaceCount lines over the screen, and 50 finer ones) dim it by up to 36%.
// _UseOnText > 0 replaces the sprite's colour with white, for font atlases that store only alpha.
// Otherwise it is the UI default shader of the original's Unity version: the RectMask2D clip
// rectangle, the mask stencil, and the UNITY_UI_ALPHACLIP toggle (discards alpha below 0.001).
//
// [Toggle] on _UseOnText and _RandomJitter declares no keyword here, as in the original, which only
// read their values.
//
// Rebuilt for URP from the original's single pass, named "Default" as Unity's UI shaders are.
// It is forward-only, so cameras draw it for world-space and camera-space canvases in their
// transparent step; screen-space overlay canvases are drawn by UGUI after the cameras, as in vanilla.
Shader "ZeroGravity/UI/JitterEffect"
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
        [Toggle] _UseOnText ("UseOnText", Range(0, 1)) = 0
        _JitterTexture ("JitterTexture", 2D) = "white" {}
        _JitterUV ("JitterUV", Vector) = (0, 0, 0, 0)
        _JitterDensity ("JitterDensity", Float) = 0
        _Seed ("Seed", Float) = 0
        _JitterStrength ("JitterStrength", Float) = 0
        [Toggle] _RandomJitter ("RandomJitter", Range(0, 1)) = 0
        _InterlaceCount ("InterlaceCount", Float) = 0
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
            #pragma vertex JitterVertex
            #pragma fragment JitterFragment
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_JitterTexture);
            SAMPLER(sampler_JitterTexture);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _JitterTexture_ST;
                float4 _Color;
                float4 _ClipRect;   // set by RectMask2D
                float _UseOnText;
                float2 _JitterUV;
                float _JitterDensity;
                float _Seed;
                float _JitterStrength;
                float _RandomJitter;
                float _InterlaceCount;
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
                float4 screenPos : TEXCOORD2;   // ComputeScreenPos: 0..w across the screen
            };

            // 1 inside the RectMask2D rectangle, 0 outside (UnityGet2DClipping).
            float GetClipRectMask(float2 position)
            {
                float2 inside = step(_ClipRect.xy, position) * step(position, _ClipRect.zw);
                return inside.x * inside.y;
            }

            Varyings JitterVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color * _Color;
                output.uv = input.uv;
                output.positionOS = input.positionOS;
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            float4 JitterFragment(Varyings input) : SV_Target
            {
                float t = _Time.y * 5.0 + _Seed;
                float2 screenUV = input.screenPos.xy / input.screenPos.w;

                // Blocky jitter value from two grids of different cell sizes.
                float2 jitterGridUV = screenUV * _JitterUV;
                float coarseDensity = _JitterDensity;
                float fineDensity = _JitterDensity * 1.5;
                float2 jitterUV = (floor(jitterGridUV * fineDensity) + t) / fineDensity
                    + (floor(jitterGridUV * coarseDensity) + t) / coarseDensity;
                float jitter = SAMPLE_TEXTURE2D(_JitterTexture, sampler_JitterTexture, jitterUV).r;

                // Fade in through the jitter pattern.
                float fade = input.color.a < jitter ? 0.0 : 1.0;
                float opacity = lerp(jitter, 1.0, input.color.a) * fade;

                // Scanlines.
                float coarseLines = (sin((t * 0.01 + screenUV.y) * _InterlaceCount) + 1.0) * 0.1 + 0.8;
                float fineLines = (sin(screenUV.y * 50.0 + t) + 1.0) * 0.1 + 0.8;
                opacity *= fineLines * coarseLines;

                // Sideways shift, reduced during bursts when _RandomJitter is on.
                float burst = max(sin(t * 0.5) - 0.7, 0.0) * (_SinTime.w > 0.0 ? 2.0 * _SinTime.w : 0.0) * _RandomJitter;
                float keep = (1.0 - burst * 0.3) * input.color.a;
                float2 shiftedUV = input.uv + float2((jitter * 2.5 - 0.5) * _JitterStrength, 0.0);
                float2 uv = keep * (input.uv - shiftedUV) + shiftedUV;

                float4 sprite = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);

                float4 color;
                color.a = GetClipRectMask(input.positionOS.xy) * (opacity * sprite.a);
                color.rgb = (_UseOnText > 0.0 ? 1.0 : sprite.rgb) * input.color.rgb;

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
