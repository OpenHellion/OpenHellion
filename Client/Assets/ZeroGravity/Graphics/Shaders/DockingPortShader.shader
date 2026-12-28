// The glowing guide cone in front of docking ports (AltCorp_DockingEffect01_MAT, on
// AltCorp_DockingDoor_Module_B and the docking ports of the CECA and SARA shuttles, the airlock
// module and SOE_Location002). The mesh's u coordinate runs from the port (0) outwards (1):
//  * The cone flares out along its normals by _Spread x (1 - (1 - u)^5).
//  * Bright rings scroll outwards: |frac(5u - time) x 2 - 1|^3, faded by (1 - u)^1.34, is the alpha.
//  * Colour: _Color + 2 (1 - u)^5, so it glows white near the port.
//
// Rebuilt for URP from the Amplify original, whose lighting is Unlit: its FORWARDBASE pass outputs
// the colour above, and its FORWARDADD pass adds black, so lights never change it. One forward-only
// unlit pass, alpha blended, ColorMask RGB, drawn on both sides, no depth write and no fog, like the
// original. The original pushed each vertex along its world-space normal but added that to the
// object-space position (an Amplify quirk); kept, so a rotated or scaled port flares as it did.
//
// The original had a dithered ShadowCaster (alpha x _DitherMaskLOD) and the renderers have Cast
// Shadows on, so in vanilla a shadow-casting light could draw a faint dotted shadow of the cone.
// URP has no dithered transparent shadows; this has no ShadowCaster.
//
// Cameras: the docking ports are on world layers, so MainCamera (Deferred+) draws this in its
// transparent step (queue 3000, the material doesn't override it), as vanilla's deferred MainCamera
// did in its forward transparent pass.
Shader "DockingPortShader"
{
    Properties
    {
        [HideInInspector] __dirty ("", Float) = 1
        _Color ("Color", Color) = (0, 0, 0, 0)
        _Spread ("Spread", Float) = 0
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
            #pragma vertex DockingPortVertex
            #pragma fragment DockingPortFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include_with_pragmas "Assets/OpenHellion/Graphics/Shaders/OpenHellion/ExposureAndFog.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float __dirty;
                float4 _Color;
                float _Spread;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float u : TEXCOORD0;
                // 5u - time: the scrolling rings.
                float rings : TEXCOORD1;
            };

            Varyings DockingPortVertex(Attributes input)
            {
                Varyings output;

                float fromTip = 1.0 - input.uv.x;
                float fromTip4 = fromTip * fromTip;
                fromTip4 *= fromTip4;
                float flare = (1.0 - fromTip * fromTip4) * _Spread;

                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 positionOS = input.positionOS.xyz + flare * normalWS;
                output.positionCS = TransformObjectToHClip(positionOS);

                output.u = input.uv.x;
                output.rings = input.uv.x * 5.0 - _Time.y;
                return output;
            }

            float4 DockingPortFragment(Varyings input) : SV_Target
            {
                float ring = abs(frac(input.rings) * 2.0 - 1.0);
                ring = ring * ring * ring;

                float fromTip = 1.0 - input.u;
                float alpha = min(ring * pow(fromTip, 1.34), 1.0);

                float fromTip4 = fromTip * fromTip;
                fromTip4 *= fromTip4;
                float3 color = 2.0 * fromTip * fromTip4 + _Color.rgb;
                return float4(ApplyExposureAndFog(color, alpha, FOG_BLEND_ALPHA, input.positionCS), alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
