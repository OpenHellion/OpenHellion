// Helmet visor post effect over MainCamera's image, set up by GlassPostEffect (on MainCamera in
// FirstPersonCharacter.prefab). It is drawn the way Graphics.Blit draws, which binds the camera
// image as _MainTex.
// _LowerHelmet (0 = visor up, 1 = down) blends from the plain image to the visor look:
//  * a reflection: the image mirrored through the screen centre and scaled towards it by
//    (1 - displacement.r) ^ _RefractionStrength * _RefractionIntensity, times that same falloff,
//    minus _ReflectionCap, times _ReflectionIntensity;
//  * dirt: _DirtTexture * _DirtIntensity, hidden where the image is bright;
//  * the two are desaturated towards their luminance by _ReflectionSaturation (1 = grey, negative
//    values saturate), added to the image and multiplied by _GlassTint (alpha included).
// The UV is flipped vertically when _MainTex is stored upside down (_MainTex_TexelSize.y < 0), as
// the original's UNITY_UV_STARTS_AT_TOP handling did.
//
// Rebuilt for URP from the original Amplify image-effect pass: one untagged pass, Cull Off, ZTest
// Always, ZWrite Off, drawn as a blit, so its LightMode doesn't matter.
//
// Drawn by CameraImageEffectFeature (OpenHellion.Graphics), which has to be on MainRenderer and
// MainRendererWithAmbientOcclusion. Vanilla drew it from GlassPostEffect.OnRenderImage, which URP
// never calls. The feature draws it at AfterRenderingPostProcessing of MainCamera with
// CommandBuffer.Blit (same quad, matrices and _MainTex as Graphics.Blit), into MainCamera's
// colour. That matches vanilla's order: after MainCamera's post-processing, before
// EnterAtmosphereEffect (component order), and before NearCamera (FirstPerson layer) draws on top,
// so the visor doesn't cover the player's own hands and held items. While the visor is fully up
// (_LowerHelmet 0) it returns the image unchanged and the feature skips it.
Shader "ZeroGravity/Effects/GlassEffect"
{
    Properties
    {
        _MainTex ("Screen", 2D) = "black" {}
        _GlassTint ("GlassTint", Color) = (0, 0, 0, 0)
        _RefractionIntensity ("RefractionIntensity", Float) = 0
        _DisplacementTexture ("DisplacementTexture", 2D) = "white" {}
        _RefractionStrength ("RefractionStrength", Float) = 0
        _ReflectionCap ("ReflectionCap", Float) = 0
        _ReflectionIntensity ("ReflectionIntensity", Float) = 0
        _DirtTexture ("DirtTexture", 2D) = "white" {}
        _DirtIntensity ("DirtIntensity", Float) = 0
        _ReflectionSaturation ("ReflectionSaturation", Float) = 0
        _LowerHelmet ("LowerHelmet", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "GlassEffect"

            Cull Off
            ZTest Always
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex GlassVertex
            #pragma fragment GlassFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_DisplacementTexture);
            SAMPLER(sampler_DisplacementTexture);
            TEXTURE2D(_DirtTexture);
            SAMPLER(sampler_DirtTexture);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _MainTex_TexelSize;  // set by the engine; y < 0 when the source is upside down
                float4 _DisplacementTexture_ST;
                float4 _DirtTexture_ST;
                float4 _GlassTint;
                float _RefractionIntensity;
                float _RefractionStrength;
                float _ReflectionCap;
                float _ReflectionIntensity;
                float _DirtIntensity;
                float _ReflectionSaturation;
                float _LowerHelmet;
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

            Varyings GlassVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = float2(input.uv.x, _MainTex_TexelSize.y < 0.0 ? 1.0 - input.uv.y : input.uv.y);
                return output;
            }

            float4 GlassFragment(Varyings input) : SV_Target
            {
                float2 uv = input.uv;

                float displacement = SAMPLE_TEXTURE2D(_DisplacementTexture, sampler_DisplacementTexture,
                    TRANSFORM_TEX(uv, _DisplacementTexture)).r;
                float invertedDisplacement = 1.0 - displacement;
                float falloff = pow(invertedDisplacement, _RefractionStrength);

                // The image mirrored through the screen centre and pulled towards it.
                float2 reflectionUV = 1.0 - ((uv - 0.5) * (falloff * _RefractionIntensity) + 0.5);
                float3 reflectionSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, reflectionUV).rgb;
                float3 reflection = saturate(reflectionSample * falloff - _ReflectionCap);

                float4 scene = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TRANSFORM_TEX(uv, _MainTex));

                float3 dirt = SAMPLE_TEXTURE2D(_DirtTexture, sampler_DirtTexture, TRANSFORM_TEX(uv, _DirtTexture)).rgb * _DirtIntensity;
                dirt *= saturate(1.0 - scene.rgb * invertedDisplacement);

                float3 glass = reflection * _ReflectionIntensity + dirt;
                float luminance = dot(glass, float3(0.299, 0.587, 0.114));
                glass = _ReflectionSaturation * (luminance - glass) + glass;

                float4 visor = _GlassTint * (float4(glass, 0.0) + scene);
                return _LowerHelmet * (visor - scene) + scene;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
