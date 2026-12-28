// Opaque stardust particles (StardustMaterial, on the Stardust particle system in AltCorp_Shuttle_SARA).
// Unlit: the colour is _ParticleColor scaled by the particle's vertex alpha; alpha is 1.
//
// Rebuilt for URP from the Shader Forge original's FORWARDBASE pass, which ignored lighting, as a
// forward-only opaque pass. DepthOnly and DepthNormalsOnly are URP's depth prepasses for opaque
// objects; particles carry no normals here, so the depth-normals pass writes a normal facing the
// camera, as a billboard's would.
//
// The original took a ShadowCaster from its Fallback "Diffuse"; this has none. Its only camera,
// StardustCamera, draws nothing but the Stardust layer with this unlit shader, so nothing it shows
// receives those shadows.
//
// Cameras: the particles are on the Stardust layer, drawn only by StardustCamera (in the SARA scene,
// MainRenderer, Deferred+) into a render texture, in its forward-only opaque step after the G-buffer
// (StardustMaterial sets queue 2000), as vanilla's deferred StardustCamera drew this forward-only
// shader after its deferred lighting.
Shader "ZeroGravity/Particles/StardustShader"
{
    Properties
    {
        _ParticleColor ("ParticleColor", Color) = (1, 0.8523327, 0.2352941, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
        }
        LOD 100

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _ParticleColor;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        Varyings StardustVertex(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            output.color = input.color;
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "Stardust"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex StardustVertex
            #pragma fragment StardustFragment
            #pragma multi_compile_fragment _ _EXPOSURE
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareExposureTexture.hlsl"

            float4 StardustFragment(Varyings input) : SV_Target
            {
                return float4(ClampExposed(GetPreExposureMultiplier() * input.color.a * _ParticleColor.rgb), 1.0);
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
            #pragma vertex StardustVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            half DepthOnlyFragment(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // The depth-normals pass of forward-only shaders: the forward renderer draws it as
        // DepthNormals, and Deferred+ uses it to add this surface's normals to the G-buffer.
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }

            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex StardustVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing

            void DepthNormalsFragment(
                Varyings input
                , out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                // Facing the camera, as a particle billboard does.
                float3 normalWS = -GetViewForwardDir();
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                outNormalWS = half4(PackFloat2To888(saturate(octNormalWS * 0.5 + 0.5)), 0.0);
            #else
                outNormalWS = half4(normalWS, 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
