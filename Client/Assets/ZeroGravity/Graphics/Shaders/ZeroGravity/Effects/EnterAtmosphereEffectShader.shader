// Atmospheric entry heat post effect over MainCamera's image, set up by EnterAtmosphereEffect (on
// MainCamera in FirstPersonCharacter.prefab). It is drawn the way Graphics.Blit draws, which binds
// the camera image as _MainTex. _height (the script's Intensity, 0..1, from the altitude or a
// burn) sets the strength.
//
// Twenty zoomed copies of the image are added on top of it, each tinted by _heat. Copy i is scaled
// up about the screen centre by 1 + n * z, where z = frac(i / 20 + _Time.z) * _height * 0.3 runs from
// 0 to its maximum and starts over, so the copies stream outwards, and n is the sum of two _noise
// samples (red) scrolling diagonally in opposite directions, offset by i / 20. Each copy adds
// image * n * (_height * 0.3 - z) * _heat * _height * 100: strongest while it is still small.
//
// Rebuilt for URP from the original Amplify image-effect pass: one untagged pass, Cull Off, ZTest
// Always, ZWrite Off, drawn as a blit, so its LightMode doesn't matter.
//
// Drawn by CameraImageEffectFeature (OpenHellion.Graphics), which has to be on MainRenderer and
// MainRendererWithAmbientOcclusion. Vanilla drew it from EnterAtmosphereEffect.OnRenderImage,
// which URP never calls. The feature draws it at AfterRenderingPostProcessing of MainCamera with
// CommandBuffer.Blit (same quad, matrices and _MainTex as Graphics.Blit), into MainCamera's
// colour. That matches vanilla's order: after MainCamera's post-processing and the helmet visor
// (GlassEffect, component order), and before NearCamera (FirstPerson layer) draws the player's
// hands and held items on top. At _height 0 every copy is weighted by 0, so it returns the image
// unchanged and the feature skips it.
Shader "ZeroGravity/Effects/EnterAtmosphereEffectShader"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _noise ("noise", 2D) = "gray" {}
        _heat ("heat", Color) = (1, 1, 1, 1)
        _height ("Height", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "EnterAtmosphere"

            Cull Off
            ZTest Always
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex HeatVertex
            #pragma fragment HeatFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_noise);
            SAMPLER(sampler_noise);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _noise_ST;
                float4 _heat;
                float _height;
            CBUFFER_END

            static const int CopyCount = 20;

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

            Varyings HeatVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float4 HeatFragment(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);

                float2 noiseUVA = uv + _Time.y;
                float2 noiseUVB = uv - _Time.y;
                float maxZoom = _height * 0.3;

                [loop]
                for (int i = 0; i < CopyCount; i++)
                {
                    float offset = (float)i * 0.05;

                    float noiseA = SAMPLE_TEXTURE2D(_noise, sampler_noise, offset + noiseUVA).r;
                    float noiseB = SAMPLE_TEXTURE2D(_noise, sampler_noise, offset + noiseUVB).r;
                    float noise = saturate(noiseA + noiseB);

                    precise float zoom = frac(offset + _Time.z) * _height * 0.3;   // precise: keeps the original's rounding
                    float scale = zoom * noise + 1.0;
                    float2 zoomedUV = uv / scale + 0.5 - 0.5 / scale;

                    float4 copy = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, zoomedUV);
                    float weight = maxZoom * noise - noise * zoom;
                    color = (weight * copy * _heat * _height) * 100.0 + color;
                }

                return color;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
