// The player's damage overlay, drawn over the whole screen by HealthPostEffect (on
// FirstPersonCharacter's camera) with Graphics.Blit(source, destination, material):
//  * Suffocation blur: when _BlurAmount > 0 the scene is averaged over 2 x _BlurIterations samples
//    at pseudo-random angles and distances, stronger towards the screen edges (1 - _Vignette).
//  * Low health: the scene loses its colour towards a grey (0.25 R + 0.5 G + 0.25 B) and darkens
//    towards _Vignette as _Health falls from 1 to 0.
//  * Hits: _BloodTex is multiplied in where _BloodMask's channel for the side that was hit is set
//    (red: front, green: left, blue: right, alpha: back), scaled by _HitFront/Left/Right/Back.
//  * Low pressure: _Veins is multiplied in, pulsing with sin(_Time.z), as _VeinsAppear rises.
// _VeinsMask is set by the script but the original never sampled it.
//
// Rebuilt for URP from the original's single blit pass. It keeps the original's interface
// (_MainTex, POSITION and TEXCOORD0, an untagged pass), so HealthPostEffect's Graphics.Blit can draw
// it unchanged. ZTest Always, ZWrite Off, Cull Off, as the original.
//
// URP never calls OnRenderImage, so HealthPostEffect doesn't run in the project as it stands, and
// nothing draws this. A renderer feature (or the script ported to one) has to blit it after
// post-processing on MainCamera's stack, with the camera colour as _MainTex. Vanilla drew it at the
// end of the camera that carries HealthPostEffect.
Shader "Hid/HealthEffects"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _BloodTex ("Blood Texture", 2D) = "white" {}
        _BloodMask ("Blood Mask", 2D) = "black" {}
        _HitFront ("HitFront", Range(0, 1)) = 0
        _HitBack ("HitBack", Range(0, 1)) = 0
        _HitLeft ("HitLeft", Range(0, 1)) = 0
        _HitRight ("HitRight", Range(0, 1)) = 0
        _Health ("Health", Range(0, 1)) = 1
        _Vignette ("Vignette", 2D) = "white" {}
        _Veins ("Veins", 2D) = "white" {}
        _VeinsMask ("Veins Mask", 2D) = "white" {}
        _VeinsAppear ("VeinsAppear", Range(0, 1)) = 1
        _BlurIterations ("BlurIterations", Float) = 1
        _BlurAmount ("BlurAmount", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "HealthEffects"

            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex HealthEffectsVertex
            #pragma fragment HealthEffectsFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);    SAMPLER(sampler_MainTex);
            TEXTURE2D(_BloodTex);   SAMPLER(sampler_BloodTex);
            TEXTURE2D(_BloodMask);  SAMPLER(sampler_BloodMask);
            TEXTURE2D(_Vignette);   SAMPLER(sampler_Vignette);
            TEXTURE2D(_Veins);      SAMPLER(sampler_Veins);

            CBUFFER_START(UnityPerMaterial)
                float _HitFront;
                float _HitBack;
                float _HitLeft;
                float _HitRight;
                float _Health;
                float _VeinsAppear;
                float _BlurIterations;
                float _BlurAmount;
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

            Varyings HealthEffectsVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float Hash(float2 seed)
            {
                return frac(sin(dot(seed, float2(12.9898, 78.233))) * 43758.5453);
            }

            // Two samples per iteration, on opposite sides of the pixel along a pseudo-random direction.
            float4 BlurScene(float2 uv, float edge)
            {
                int iterations = (int)_BlurIterations;
                float divisor = trunc(_BlurIterations);
                float strength = _BlurAmount * 0.2;
                float radius = edge * strength;
                float diagonal = uv.x + uv.y;

                float4 sum = 0.0;
                [loop] for (int i = 0; i < iterations; i++)
                {
                    float angle = Hash(float2(i, i)) / divisor * 20626.48;
                    float2 direction = float2(cos(angle), sin(angle));

                    float distanceA = strength * edge + Hash(float2(i, diagonal));
                    sum += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - distanceA * direction * radius) * 0.5;

                    float distanceB = strength * edge + Hash(float2(i + 2, diagonal + 24.0));
                    sum += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + distanceB * direction * radius) * 0.5;
                }
                return sum / divisor;
            }

            float4 HealthEffectsFragment(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float vignette = SAMPLE_TEXTURE2D(_Vignette, sampler_Vignette, uv).r;

                float4 scene = _BlurAmount > 0.0
                    ? BlurScene(uv, 1.0 - vignette)
                    : SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);

                float4 blood = SAMPLE_TEXTURE2D(_BloodTex, sampler_BloodTex, uv);
                float4 hits = SAMPLE_TEXTURE2D(_BloodMask, sampler_BloodMask, uv) * float4(_HitFront, _HitLeft, _HitRight, _HitBack);
                float hit = max(max(hits.w, hits.z), max(hits.y, hits.x));

                // Lose colour as health falls.
                float grey = dot(scene.rbg, float3(0.25, 0.25, 0.5));
                scene = lerp(grey, scene, _Health);

                // Veins: a threshold on the texture's red that sweeps with a pulse.
                float4 veins = SAMPLE_TEXTURE2D(_Veins, sampler_Veins, uv);
                float pulse = sin(_Time.z);
                float low = (pulse + 0.5) * _VeinsAppear * 0.5 - 0.2;
                float high = _VeinsAppear * (pulse * 0.5 + 0.5) + 0.2;
                veins = lerp(veins, 1.0, saturate((veins.r - low) / (high - low)));

                blood = lerp(blood, 1.0, 1.0 - hit);
                scene *= blood;

                float darkening = lerp(vignette, 1.0, _Health);
                return veins * (darkening * scene);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
