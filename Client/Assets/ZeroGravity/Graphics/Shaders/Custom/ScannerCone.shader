// The radar scanning cone on ship icons in the navigation map (ScannerCone and ScannerConeScanning,
// on MapObjectShip). Emission: _ScannerColor x _ColorStrength. Alpha: _GradientMask's red (at
// uv x _MaskTile + _MaskOffset) x _ScannerTexture's red, read along the cone at uv.y x
// _ScannerTextureTiling (both texture coordinates), scrolling with _ScannerPanningSpeed when
// _SCANNERPANNINGONOFF_ON is set.
//
// Rebuilt for URP from the Amplify original, a transparent Standard surface (alpha:fade) with black
// albedo, metallic 0 and smoothness 0: what the lights add is only a faint 4% specular sheen and the
// roughest reflection probe mip, under the emission. Its FORWARDBASE and FORWARDADD passes become one
// forward-only pass lit by URP's PBR (UniversalFragmentPBR) with those surface inputs, so URP's BRDF
// and light falloff replace the built-in ones, and every additional light comes from the Forward+ /
// Deferred+ cluster loop or the Forward per-object list. No shadows are received (transparent
// surfaces never did in the built-in pipeline) and there is no fog (the original had no fog
// variants). Alpha blended (not premultiplied), ColorMask RGB, drawn on both sides with the
// front-face normal, no depth write, as the original.
//
// Known difference under a light: the built-in Standard BRDF applied Schlick Fresnel to the direct
// specular (4% rising to 100% where the light grazes the surface), URP's direct specular stays at 4%.
// render_compare with a white main light measured the original up to 0.24 brighter at grazing light
// angles; emission and alpha are identical.
//
// The original had a dithered ShadowCaster (alpha x _DitherMaskLOD) and the renderer has Cast Shadows
// on. URP has no dithered transparent shadows; this has no ShadowCaster. Whether a shadow-casting
// light reaches the Map layer hasn't been checked; if one does, its faint dotted shadow is lost.
//
// Cameras: map scripts put the ship objects on the Map layer (MapObjectShip, SetLayerRecursively), so
// MapCamera (Forward+, 0.01-1000) or MapCameraFar (Deferred+, 999-1e10) draws it in its transparent
// step (queue 3000; MapObjectShip changes only the icon's queue, not the cone's), as vanilla's
// MapCamera and MapCameraFar did.
Shader "Custom/ScannerCone"
{
    Properties
    {
        _ScannerTexture ("ScannerTexture", 2D) = "white" {}
        _ScannerTextureTiling ("ScannerTextureTiling", Float) = 1
        _ColorStrength ("ColorStrength", Range(0, 5)) = 0
        [HDR] _ScannerColor ("ScannerColor", Color) = (0, 0.4726329, 1, 0)
        [Toggle(_SCANNERPANNINGONOFF_ON)] _ScannerPanningONOFF ("ScannerPanning ON/OFF", Float) = 0
        _ScannerPanningSpeed ("ScannerPanningSpeed", Float) = 1
        _GradientMask ("GradientMask", 2D) = "white" {}
        _MaskTile ("MaskTile", Float) = 0.84
        _MaskOffset ("MaskOffset", Float) = -0.66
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ScannerConeVertex
            #pragma fragment ScannerConeFragment
            #pragma multi_compile_fragment _ _EXPOSURE

            #pragma shader_feature_local _SCANNERPANNINGONOFF_ON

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

            TEXTURE2D(_ScannerTexture);     SAMPLER(sampler_ScannerTexture);
            TEXTURE2D(_GradientMask);       SAMPLER(sampler_GradientMask);

            CBUFFER_START(UnityPerMaterial)
                float4 _ScannerTexture_ST;
                float _ScannerTextureTiling;
                float _ColorStrength;
                float4 _ScannerColor;
                float _ScannerPanningONOFF;
                float _ScannerPanningSpeed;
                float4 _GradientMask_ST;
                float _MaskTile;
                float _MaskOffset;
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

            Varyings ScannerConeVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _texcoord);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            float4 ScannerConeFragment(Varyings input) : SV_Target
            {
                float along = input.uv.y * _ScannerTextureTiling;
                #if defined(_SCANNERPANNINGONOFF_ON)
                    along = _Time.y * _ScannerPanningSpeed + along;
                #endif
                float scanner = SAMPLE_TEXTURE2D(_ScannerTexture, sampler_ScannerTexture, along.xx).r;
                float mask = SAMPLE_TEXTURE2D(_GradientMask, sampler_GradientMask, input.uv * _MaskTile + _MaskOffset).r;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = 0.0;
                surfaceData.metallic = 0.0;
                surfaceData.smoothness = 0.0;
                surfaceData.occlusion = 1.0;
                surfaceData.emission = _ScannerColor.rgb * _ColorStrength;
                surfaceData.alpha = mask * scanner;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalize(input.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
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
