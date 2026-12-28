// Framed pictures with fake depth (Picture_Actaeon01_MAT, Picture_Atlas01_MAT). Five picture layers are
// stacked back to front (_level5 at the back, _Level1 at the front); each layer's alpha lays it over the
// ones behind. Each layer is shifted along the surface by its height: (height - 0.5) * 0.05 * the
// view direction in tangent space, so layers at different heights slide against each other as the
// viewer moves. Metallic is _Metallic, smoothness 1 - _Roughness.r, and _Normal is a normal map.
// There is no emission and no occlusion.
//
// Rebuilt for URP from the Shader Forge original's DEFERRED pass (UniversalGBuffer); its FORWARDBASE and
// FORWARDADD become one UniversalForward pass, used by the forward renderers. The original took no
// ambient light from probes (its DEFERRED pass wrote no ambient into the emission target, and
// FORWARDBASE had no light probe term), so baked GI is 0 here too. Reflection probes still apply, as
// vanilla's deferred reflections did to every G-buffer pixel. No fog, as the original had none.
// The tangent-space view direction uses the original's per-vertex bitangent, cross(N, T) * tangent.w,
// normalized and interpolated (without URP's odd-negative-scale sign).
//
// The original's ShadowCaster came from its Fallback "Diffuse" (Legacy Shaders/VertexLit); this has
// URP's own. The Shader Forge inspector isn't in the project, so the default inspector is used.
//
// Cameras: the pictures are props on world layers, so MainCamera (Deferred+) draws them in its
// G-buffer pass (queue 2000), as vanilla's deferred MainCamera did. Queue and material are as in the
// project (queue -1, the shader's).
Shader "ZeroGravity/Effects/PictureParallax"
{
    Properties
    {
        _level5 ("level5", 2D) = "white" {}
        _Level5Height ("Level5 Height", Float) = 0
        _Level4 ("Level4", 2D) = "white" {}
        _Level4Height ("Level4 Height", Float) = 0
        _Level3 ("Level3", 2D) = "white" {}
        _Level3Height ("Level3 Height", Float) = 0
        _Level2 ("Level2", 2D) = "white" {}
        _Level2Height ("Level2 Height", Float) = 0
        _Level1 ("Level1", 2D) = "white" {}
        _Level1Height ("Level1 Height", Float) = 0
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Roughness ("Roughness", 2D) = "white" {}
        _Normal ("Normal", 2D) = "bump" {}
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "UniversalMaterialType" = "Lit"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #if defined(LOD_FADE_CROSSFADE)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
        #endif

        CBUFFER_START(UnityPerMaterial)
            float4 _level5_ST;
            float4 _Level4_ST;
            float4 _Level3_ST;
            float4 _Level2_ST;
            float4 _Level1_ST;
            float4 _Roughness_ST;
            float4 _Normal_ST;
            float _Level5Height;
            float _Level4Height;
            float _Level3Height;
            float _Level2Height;
            float _Level1Height;
            float _Metallic;
        CBUFFER_END

        TEXTURE2D(_level5);     SAMPLER(sampler_level5);
        TEXTURE2D(_Level4);     SAMPLER(sampler_Level4);
        TEXTURE2D(_Level3);     SAMPLER(sampler_Level3);
        TEXTURE2D(_Level2);     SAMPLER(sampler_Level2);
        TEXTURE2D(_Level1);     SAMPLER(sampler_Level1);
        TEXTURE2D(_Roughness);  SAMPLER(sampler_Roughness);
        TEXTURE2D(_Normal);     SAMPLER(sampler_Normal);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv0 : TEXCOORD0;
            float2 uv1 : TEXCOORD1;     // lightmap UVs, used only by the Meta pass
            float2 uv2 : TEXCOORD2;     // dynamic lightmap UVs, used only by the Meta pass
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // Tangent frame as the original builds it per vertex: normal and tangent normalized, bitangent
        // cross(N, T) * tangent.w normalized.
        void GetTangentFrame(Attributes input, out float3 normalWS, out float3 tangentWS, out float3 bitangentWS)
        {
            normalWS = TransformObjectToWorldNormal(input.normalOS);
            tangentWS = TransformObjectToWorldDir(input.tangentOS.xyz);
            bitangentWS = normalize(cross(normalWS, tangentWS) * input.tangentOS.w);
        }

        // One picture layer, shifted by its height along the tangent-space view direction.
        half4 SampleLayer(TEXTURE2D_PARAM(layer, samplerLayer), float4 layerST, float height, float2 uv, float2 viewTS)
        {
            float2 shiftedUV = ((height - 0.5) * 0.05) * viewTS + uv;
            return SAMPLE_TEXTURE2D(layer, samplerLayer, shiftedUV * layerST.xy + layerST.zw);
        }

        // The five layers, back to front, each laid over the ones behind by its alpha.
        half3 GetPictureColor(float2 uv, float2 viewTS)
        {
            half3 color = SampleLayer(TEXTURE2D_ARGS(_level5, sampler_level5), _level5_ST, _Level5Height, uv, viewTS).rgb;
            half4 layer4 = SampleLayer(TEXTURE2D_ARGS(_Level4, sampler_Level4), _Level4_ST, _Level4Height, uv, viewTS);
            color = lerp(color, layer4.rgb, layer4.a);
            half4 layer3 = SampleLayer(TEXTURE2D_ARGS(_Level3, sampler_Level3), _Level3_ST, _Level3Height, uv, viewTS);
            color = lerp(color, layer3.rgb, layer3.a);
            half4 layer2 = SampleLayer(TEXTURE2D_ARGS(_Level2, sampler_Level2), _Level2_ST, _Level2Height, uv, viewTS);
            color = lerp(color, layer2.rgb, layer2.a);
            half4 layer1 = SampleLayer(TEXTURE2D_ARGS(_Level1, sampler_Level1), _Level1_ST, _Level1Height, uv, viewTS);
            return lerp(color, layer1.rgb, layer1.a);
        }

        // Like the built-in pipeline's UnpackNormal: DXT5nm keeps x in alpha (alpha is 1 for other formats).
        half3 UnpackPictureNormal(half4 packedNormal)
        {
            packedNormal.x *= packedNormal.w;
            half3 normal;
            normal.xy = packedNormal.xy * 2.0 - 1.0;
            normal.z = sqrt(1.0 - min(dot(normal.xy, normal.xy), 1.0));
            return normal;
        }

        half3 SampleNormalTS(float2 uv)
        {
            return UnpackPictureNormal(SAMPLE_TEXTURE2D(_Normal, sampler_Normal, TRANSFORM_TEX(uv, _Normal)));
        }

        // As the original: interpolated tangent and bitangent, the normal renormalized per pixel.
        float3 TransformPictureNormalToWorld(half3 normalTS, float3 normalWS, float3 tangentWS, float3 bitangentWS)
        {
            return normalize(normalTS.x * tangentWS + normalTS.y * bitangentWS + normalTS.z * normalize(normalWS));
        }

        void InitializeSurfaceData(float2 uv, float2 viewTS, out SurfaceData surfaceData)
        {
            surfaceData = (SurfaceData)0;
            surfaceData.albedo = GetPictureColor(uv, viewTS);
            surfaceData.alpha = 1.0;
            surfaceData.metallic = _Metallic;
            surfaceData.smoothness = 1.0 - SAMPLE_TEXTURE2D(_Roughness, sampler_Roughness, TRANSFORM_TEX(uv, _Roughness)).r;
            surfaceData.occlusion = 1.0;
            surfaceData.emission = 0.0;
            surfaceData.normalTS = SampleNormalTS(uv);
        }

        // ---------------------------------------------------------------------
        // Vertex data shared by the ForwardLit and GBuffer passes
        // ---------------------------------------------------------------------

        struct LitVaryings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            float3 normalWS : TEXCOORD2;
            float3 tangentWS : TEXCOORD3;
            float3 bitangentWS : TEXCOORD4;
        #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
            float4 shadowCoord : TEXCOORD5;
        #endif
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        LitVaryings LitVertex(Attributes input)
        {
            LitVaryings output = (LitVaryings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

            output.positionWS = mul(UNITY_MATRIX_M, input.positionOS).xyz;
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            GetTangentFrame(input, output.normalWS, output.tangentWS, output.bitangentWS);
            output.uv = input.uv0;

        #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
            output.shadowCoord = TransformWorldToShadowCoord(output.positionWS);
        #endif
            return output;
        }

        // The view direction in the (unnormalized, interpolated) tangent frame, for the parallax shift.
        float2 GetViewDirectionTS(LitVaryings input)
        {
            float3 viewDirectionWS = normalize(_WorldSpaceCameraPos - input.positionWS);
            return float2(dot(input.tangentWS, viewDirectionWS), dot(input.bitangentWS, viewDirectionWS));
        }

        void InitializeInputData(LitVaryings input, half3 normalTS, out InputData inputData)
        {
            inputData = (InputData)0;
            inputData.positionWS = input.positionWS;
            inputData.positionCS = input.positionCS;
            inputData.normalWS = TransformPictureNormalToWorld(normalTS, input.normalWS, input.tangentWS, input.bitangentWS);
            inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
        #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
            inputData.shadowCoord = input.shadowCoord;
        #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
            inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
        #else
            inputData.shadowCoord = float4(0, 0, 0, 0);
        #endif
            inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            inputData.preExposureMultiplier = GetPreExposureMultiplier();
            // No ambient light from probes or lightmaps, as in the original.
        #if defined(_SCREEN_SPACE_IRRADIANCE)
            inputData.bakedGI = SampleScreenSpaceGI(input.positionCS.xy, GetInvPreExposureMultiplier());
        #else
            inputData.bakedGI = 0.0;
        #endif
            inputData.shadowMask = half4(1, 1, 1, 1);
        }

        SurfaceData GetLitSurfaceData(LitVaryings input)
        {
            SurfaceData surfaceData;
            InitializeSurfaceData(input.uv, GetViewDirectionTS(input), surfaceData);
            return surfaceData;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LitVertex
            #pragma fragment ForwardFragment

            // URP Lit's lighting keywords, without lightmaps, light probes and fog, which the original lacked.
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _VOLUMETRIC_FOG
            #pragma multi_compile_fragment _ _EXPOSURE
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            void ForwardFragment(
                LitVaryings input
                , out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surfaceData = GetLitSurfaceData(input);
            #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(input.positionCS);
            #endif

                InputData inputData;
                InitializeInputData(input, surfaceData.normalTS, inputData);
            #if defined(_DBUFFER)
                ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
            #endif

                URP_LIGHT_ACCUM4 color = UniversalFragmentPBR(inputData, surfaceData);
                outColor = half4(ClampExposed(inputData.preExposureMultiplier * color.rgb), 1.0);
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "GBuffer"
            Tags { "LightMode" = "UniversalGBuffer" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma exclude_renderers gles3 glcore
            #pragma vertex LitVertex
            #pragma fragment GBufferFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _RENDER_PASS_ENABLED
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ _EXPOSURE
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/GBufferOutput.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/GBufferOutputFormat.hlsl"

            GBufferFragOutput GBufferFragment(LitVaryings input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surfaceData = GetLitSurfaceData(input);
            #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(input.positionCS);
            #endif

                InputData inputData;
                InitializeInputData(input, surfaceData.normalTS, inputData);
            #if defined(_DBUFFER)
                ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
            #endif

                // Direct lights are applied by the deferred lighting pass. The G-buffer's colour target
                // takes the reflection probes' specular (baked GI is 0) plus emission (none).
                BRDFData brdfData;
                InitializeBRDFData(surfaceData.albedo, surfaceData.metallic, surfaceData.specular, surfaceData.smoothness,
                                   surfaceData.alpha, brdfData);
                URP_LIGHT_ACCUM3 globalIllumination = GlobalIllumination(brdfData, (BRDFData)0, 0, inputData.bakedGI, surfaceData.occlusion,
                                                              inputData.positionWS, inputData.normalWS, inputData.viewDirectionWS,
                                                              inputData.normalizedScreenSpaceUV);

                return PackGBuffersBRDFData(brdfData, inputData, surfaceData.smoothness,
                                            ClampExposed(inputData.preExposureMultiplier * (surfaceData.emission + globalIllumination)),
                                            surfaceData.occlusion);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment

            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVaryings ShadowVertex(Attributes input)
            {
                ShadowVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 ShadowFragment(ShadowVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
            #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(input.positionCS);
            #endif
                return 0;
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
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            struct DepthOnlyVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthOnlyVaryings DepthOnlyVertex(Attributes input)
            {
                DepthOnlyVaryings output = (DepthOnlyVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthOnlyFragment(DepthOnlyVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(input.positionCS);
            #endif
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LitVertex
            #pragma fragment DepthNormalsFragment

            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _WRITE_SMOOTHNESS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            void DepthNormalsFragment(
                LitVaryings input
                , out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(input.positionCS);
            #endif

                // Normal-mapped normals for SSAO and other screen-space effects.
                half3 normalTS = SampleNormalTS(input.uv);
                outNormalWS = half4(TransformPictureNormalToWorld(normalTS, input.normalWS, input.tangentWS, input.bitangentWS), 0.0);
            #if defined(_WRITE_SMOOTHNESS)
                outNormalWS.a = 1.0 - SAMPLE_TEXTURE2D(_Roughness, sampler_Roughness, TRANSFORM_TEX(input.uv, _Roughness)).r;
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }

            ColorMask RG

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MotionVectorsVertex
            #pragma fragment MotionVectorsFragment

            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Assets/OpenHellion/Graphics/Shaders/OpenHellion/MotionVectorsPass.hlsl"
            ENDHLSL
        }

        // Albedo for the lightmapper, seen straight on (no parallax shift).
        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }

            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex MetaPassVertex
            #pragma fragment MetaPassFragment
            #pragma shader_feature EDITOR_VISUALIZATION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

            struct MetaVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            #ifdef EDITOR_VISUALIZATION
                float2 VizUV : TEXCOORD1;
                float4 LightCoord : TEXCOORD2;
            #endif
            };

            MetaVaryings MetaPassVertex(Attributes input)
            {
                MetaVaryings output = (MetaVaryings)0;
                output.positionCS = UnityMetaVertexPosition(input.positionOS.xyz, input.uv1, input.uv2);
                output.uv = input.uv0;
            #ifdef EDITOR_VISUALIZATION
                UnityEditorVizData(input.positionOS.xyz, input.uv0, input.uv1, input.uv2, output.VizUV, output.LightCoord);
            #endif
                return output;
            }

            half4 MetaPassFragment(MetaVaryings input) : SV_Target
            {
                MetaInput metaInput = (MetaInput)0;
                metaInput.Albedo = GetPictureColor(input.uv, float2(0.0, 0.0));
                metaInput.Emission = 0.0;
            #ifdef EDITOR_VISUALIZATION
                metaInput.VizUV = input.VizUV;
                metaInput.LightCoord = input.LightCoord;
            #endif
                return UnityMetaFragment(metaInput);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
