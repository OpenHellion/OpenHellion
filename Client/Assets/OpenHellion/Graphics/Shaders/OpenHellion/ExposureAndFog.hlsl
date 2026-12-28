// Auto exposure and volumetric fog for effects that the world cameras blend over the scene.
// Pull it in with #include_with_pragmas, after Core.hlsl.
#ifndef OPENHELLION_EXPOSURE_AND_FOG_INCLUDED
#define OPENHELLION_EXPOSURE_AND_FOG_INCLUDED

#pragma multi_compile_fragment _ _EXPOSURE
#pragma multi_compile_fragment _FOG_ANALYTIC _FOG_VOLUMETRIC

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/VolumetricFog.hlsl"

// The blend modes MixVolumetricFog knows.
#define FOG_BLEND_ALPHA 0.0
#define FOG_BLEND_ADDITIVE 2.0

float3 ApplyExposureAndFog(float3 color, float alpha, float fogBlendMode, float4 positionCS)
{
    color = ClampExposed(GetPreExposureMultiplier() * color);
    return MixVolumetricFog(color, alpha, fogBlendMode, false, positionCS);
}

#endif
