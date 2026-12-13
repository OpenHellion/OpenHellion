// Gravitational lensing around a black hole, drawn over the whole screen by the Lens script
// (Graphics.Blit(source, destination, material), on FirstPersonCharacter's camera). Each pixel reads
// the scene from a point pulled towards or pushed away from _Position (the black hole's screen
// position, 0..1), by 1 - 2 _Rad / d^2, where d is the pixel's distance from it with x divided by
// _Ratio, times sqrt(_Distance) (the camera's distance from the black hole). The script sets all
// four values every frame; they aren't properties, as in the original.
//
// Rebuilt for URP from the original's single blit pass. It keeps the original's interface
// (_MainTex, POSITION and TEXCOORD0, an untagged pass), so Lens's Graphics.Blit can draw it
// unchanged. ZTest Always, ZWrite Off, Cull Off, as the original.
//
// URP never calls OnRenderImage, so Lens doesn't run in the project as it stands, and nothing draws
// this. It only drew in vanilla when Lens had a black hole (BH) assigned; a renderer feature would
// have to blit it for it to work again.
Shader "Gravitation Lensing Shader"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "GravitationLensing"

            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LensingVertex
            #pragma fragment LensingFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            // Set by the Lens script.
            float2 _Position;
            float _Rad;
            float _Ratio;
            float _Distance;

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

            Varyings LensingVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float4 LensingFragment(Varyings input) : SV_Target
            {
                float2 offset = input.uv - _Position;
                float distance = length(float2(offset.x / _Ratio, offset.y)) * sqrt(_Distance);
                float bend = 1.0 - 2.0 * _Rad / (distance * distance);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, offset * bend + _Position);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
