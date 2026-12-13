// Holographic ring of the basketball hoop prop (Hoop_MAT on AltCorp_Cosmetic_BasketballHoop01).
// Additive. Two parts:
//  * rings: _MainTex times _animTex, which is read along the distance from the centre of the second
//    UV set (TEXCOORD2) and scrolled outwards at _animSpeed (in _Time.x units);
//  * intersection glow: where the hologram is close in front of the scene behind it, _glowTex (read
//    along its U) is added, times _multiplier. The gap to the scene, as a fraction of half the far
//    plane, goes through 1 - smoothstep(0, 1, gap), is remapped from _min.._max to 0..1 and raised to
//    _power. Pixels behind the scene read the glow texture at U = 0.
//
// Rebuilt for URP from the original's single unlit pass. It is forward-only, additive, and in the
// Transparent queue, and it writes depth, as the original did (its pass leaves ZWrite on).
//
// Cameras: the prop is on world layers, so MainCamera (Deferred+) draws it in its transparent step.
// It reads the camera depth texture (SampleSceneDepth). Vanilla's deferred MainCamera had that
// texture, made from the G-buffer, before its transparent objects drew. In URP:
//  * MainRendererWithAmbientOcclusion (ambient occlusion on): SSAO requests depth right after the
//    G-buffer, so the copy is made before this draws. Correct.
//  * MainRenderer (ambient occlusion off): Copy Depth Mode is After Transparents, so the copy is
//    made after this draws, and the pass reads whatever an earlier camera or frame left bound: the
//    glow comes and goes wrongly. Fix in the project: set MainRenderer.asset's Depth Texture Mode
//    (Copy Depth Mode) to After Opaques, or add a renderer feature whose pass calls
//    ConfigureInput(ScriptableRenderPassInput.Depth) before transparents.
Shader "ZeroGravity/Effects/HoopHoloShader"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _min ("Min", Float) = 0
        _max ("Max", Float) = 1
        _multiplier ("Multiplier", Float) = 1
        _power ("Power", Float) = 1
        _glowTex ("Glow Texture", 2D) = "white" {}
        _animTex ("Anim Texture", 2D) = "white" {}
        _animSpeed ("Anim Speed", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }
        LOD 100

        Pass
        {
            Name "HoopHolo"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend One One

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex HoopVertex
            #pragma fragment HoopFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_glowTex);
            SAMPLER(sampler_glowTex);
            TEXTURE2D(_animTex);
            SAMPLER(sampler_animTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _glowTex_ST;
                float4 _animTex_ST;
                float _min;
                float _max;
                float _multiplier;
                float _power;
                float _animSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 ringUV : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 ringUV : TEXCOORD1;
                float depth01 : TEXCOORD2;  // distance from the camera, as a fraction of the far plane
            };

            Varyings HoopVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.depth01 = output.positionCS.w * _ProjectionParams.w;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.ringUV = input.ringUV;
                return output;
            }

            float4 HoopFragment(Varyings input) : SV_Target
            {
                // Intersection glow.
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneDepth01 = Linear01Depth(SampleSceneDepth(screenUV), _ZBufferParams);
                float gap = sceneDepth01 - input.depth01;

                float closeness = saturate(gap * (1.0 / (_ProjectionParams.w * 0.5)));
                closeness = 1.0 - closeness * closeness * (3.0 - 2.0 * closeness);
                float glowU = pow(saturate((closeness - _min) / (_max - _min)), _power);
                glowU = gap > 0.0 ? glowU : 0.0;
                float4 glow = SAMPLE_TEXTURE2D(_glowTex, sampler_glowTex, float2(glowU, 0.0));

                // Rings scrolling out from the centre.
                float distanceFromCentre = length(input.ringUV - 0.5);
                float4 rings = SAMPLE_TEXTURE2D(_animTex, sampler_animTex, float2(distanceFromCentre * 0.5 - _animSpeed * _Time.x, 0.0));
                float4 color = rings * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);

                return glow * _multiplier + color;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
