// The navigation map's fuzzy scan result and warp start/end spheres (FuzzyScanSphere, WarpStartSphere,
// WarpEndSphere, on MapObjectFuzzyScan, MapObjectWarpStartNear/Far and MapObjectWarpEnd).
// Emission: _MainTexture (read along the mesh at uv.y x _MainTextureTiling, scrolling with
// _MainTexturePanningSpeed, both texture coordinates) x _MainTextureColor x _MainTextureIntensity,
// plus a rim of _FresnelColor x _FresnelScale x (1 - N.V)^_FresnelPower. Alpha: _Mask's red (at
// uv x _MaskTile + _MaskOffset) x _PannerTexture's red (read like _MainTexture, with _PanningSpeed and
// _PannerTextureTiling) x _GeneralOpacity.
//
// Rebuilt for URP from the Amplify original, a transparent Standard surface (alpha:fade) with black
// albedo, metallic 0 and smoothness 0: what the lights add is only a faint 4% specular sheen and the
// roughest reflection probe mip, under the emission. Its FORWARDBASE and FORWARDADD passes become one
// forward-only pass lit by URP's PBR (UniversalFragmentPBR) with those surface inputs, so URP's BRDF
// and light falloff replace the built-in ones, and every additional light comes from the Forward+ /
// Deferred+ cluster loop or the Forward per-object list. No shadows are received (transparent
// surfaces never did in the built-in pipeline) and there is no fog (the original had no fog
// variants). Alpha blended (not premultiplied), ColorMask RGB, back faces culled, no depth write, as
// the original. The rim uses the interpolated normal without normalizing it, as the original did.
//
// Known difference under a light: the built-in Standard BRDF applied Schlick Fresnel to the direct
// specular (4% rising to 100% where the light grazes the surface), URP's direct specular stays at 4%.
// render_compare with a white main light measured the original up to 0.24 brighter at grazing light
// angles; emission and alpha are identical.
//
// The original had a dithered ShadowCaster (alpha x _DitherMaskLOD) and the renderers have Cast
// Shadows on. URP has no dithered transparent shadows; this has no ShadowCaster. Whether a
// shadow-casting light reaches the Map layer hasn't been checked; if one does, its faint dotted
// shadow is lost.
//
// Cameras: map scripts put these objects on the Map layer (MapObjectFixedPosition,
// MapObjectWarpStart: SetLayerRecursively), so MapCamera (Forward+, 0.01-1000) or MapCameraFar
// (Deferred+, 999-1e10) draws them in its transparent step (the materials set queue 3000, the same as
// the shader's), as vanilla's MapCamera and MapCameraFar did.
Shader "Custom/FuzzyObject"
{
    Properties
    {
        _MainTexture ("MainTexture", 2D) = "white" {}
        _MainTextureTiling ("MainTextureTiling", Float) = 0
        [HDR] _MainTextureColor ("MainTextureColor", Color) = (0, 0, 0, 0)
        _MainTextureIntensity ("MainTextureIntensity", Range(0, 10)) = 0
        _MainTexturePanningSpeed ("MainTexturePanningSpeed", Float) = 1
        _PannerTexture ("PannerTexture", 2D) = "white" {}
        _PanningSpeed ("PanningSpeed", Float) = 1
        _PannerTextureTiling ("PannerTextureTiling", Float) = 1
        _Mask ("Mask", 2D) = "white" {}
        _MaskTile ("MaskTile", Float) = 0.84
        _MaskOffset ("MaskOffset", Float) = -0.66
        [HDR] _FresnelColor ("FresnelColor", Color) = (0, 0, 0, 0)
        _FresnelScale ("FresnelScale", Float) = 0
        _FresnelPower ("FresnelPower", Float) = 0
        _GeneralOpacity ("GeneralOpacity", Range(0, 1)) = 0
        [HideInInspector] _texcoord ("", 2D) = "white" {}
        [HideInInspector] __dirty ("", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "IsEmissive" = "true"
        }

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex FuzzyObjectVertex
            #pragma fragment FuzzyObjectFragment
            #pragma multi_compile_fragment _ _EXPOSURE

            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareExposureTexture.hlsl"

            TEXTURE2D(_MainTexture);    SAMPLER(sampler_MainTexture);
            TEXTURE2D(_PannerTexture);  SAMPLER(sampler_PannerTexture);
            TEXTURE2D(_Mask);           SAMPLER(sampler_Mask);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTexture_ST;
                float _MainTextureTiling;
                float4 _MainTextureColor;
                float _MainTextureIntensity;
                float _MainTexturePanningSpeed;
                float4 _PannerTexture_ST;
                float _PanningSpeed;
                float _PannerTextureTiling;
                float4 _Mask_ST;
                float _MaskTile;
                float _MaskOffset;
                float4 _FresnelColor;
                float _FresnelScale;
                float _FresnelPower;
                float _GeneralOpacity;
                float4 _texcoord_ST;
                float __dirty;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings FuzzyObjectVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _texcoord);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            float4 FuzzyObjectFragment(Varyings input) : SV_Target
            {
                float3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                float rim = pow(1.0 - dot(input.normalWS, viewDirectionWS), _FresnelPower) * _FresnelScale;
                float along = _Time.y * _MainTexturePanningSpeed + input.uv.y * _MainTextureTiling;
                float3 glow = SAMPLE_TEXTURE2D(_MainTexture, sampler_MainTexture, along.xx).rgb * _MainTextureColor.rgb;
                float3 emission = glow * _MainTextureIntensity + rim * _FresnelColor.rgb;

                float pan = _Time.y * _PanningSpeed + input.uv.y * _PannerTextureTiling;
                float panner = SAMPLE_TEXTURE2D(_PannerTexture, sampler_PannerTexture, pan.xx).r;
                float mask = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, input.uv * _MaskTile + _MaskOffset).r;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = 0.0;
                surfaceData.metallic = 0.0;
                surfaceData.smoothness = 0.0;
                surfaceData.occlusion = 1.0;
                surfaceData.emission = emission;
                surfaceData.alpha = mask * panner * _GeneralOpacity;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalize(input.normalWS);
                inputData.viewDirectionWS = viewDirectionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = 1.0;
                // The albedo is black, so ambient light (SH) adds nothing.
                inputData.bakedGI = 0.0;

                float4 color = UniversalFragmentPBR(inputData, surfaceData);
                return float4(ClampExposed(GetPreExposureMultiplier() * color.rgb), color.a);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
