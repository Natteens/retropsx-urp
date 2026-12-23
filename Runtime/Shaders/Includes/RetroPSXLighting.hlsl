#ifndef RETROPSX_LIGHTING_INCLUDED
#define RETROPSX_LIGHTING_INCLUDED

#include "RetroPSXCore.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

Light RetroPSX_GetMainLight(float3 positionWS)
{
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && defined(SHADER_STAGE_VERTEX)
    // The screen-space shadow texture only matches visible pixels, so a vertex reads the shadow map.
    // URP leaves the matrix of an unused cascade empty and does not update the split spheres then.
    Light light = GetMainLight();
    half cascade = any(_MainLightWorldToShadow[1][0].xyz != 0.0) ? ComputeCascadeIndex(positionWS) : half(0.0);
    float4 shadowCoord = float4(mul(_MainLightWorldToShadow[cascade], float4(positionWS, 1.0)).xyz, 0.0);
    light.shadowAttenuation = SampleShadowmap(
        TEXTURE2D_ARGS(_MainLightShadowmapTexture, sampler_LinearClampCompare),
        shadowCoord, GetMainLightShadowSamplingData(), GetMainLightShadowParams(), false);
    return light;
#else
    return GetMainLight(TransformWorldToShadowCoord(positionWS));
#endif
}

half3 RetroPSX_VertexLighting(float3 positionWS, half3 normalWS, float materialStrength)
{
    half3 result = _RetroPSXAmbientColor.rgb;
    Light mainLight = RetroPSX_GetMainLight(positionWS);
    half ndotl = saturate(dot(normalWS, mainLight.direction));
    result += mainLight.color * ndotl * mainLight.distanceAttenuation * mainLight.shadowAttenuation;

    uint limit = (uint)_RetroPSXLightingParams.z;
    #if USE_CLUSTER_LIGHT_LOOP
        // Forward+: walk every visible light
        uint count = URP_FP_DIRECTIONAL_LIGHTS_COUNT + URP_FP_PROBES_BEGIN;
    #else
        uint count = (uint)GetAdditionalLightsCount();
    #endif        

    uint used = 0u;
    [loop]
    for (uint index = 0u; index < count && used < limit; index++)
    {
        Light light = GetAdditionalLight(index, positionWS, half4(1.0, 1.0, 1.0, 1.0));
        if (light.distanceAttenuation <= 0.0) continue;
        used++;
        half attenuation = light.distanceAttenuation * light.shadowAttenuation;
        result += light.color * saturate(dot(normalWS, light.direction)) * attenuation;
    }
    half profileStrength = _RetroPSXLightingParams.y * _RetroPSXLightingParams.w;
    return lerp(half3(1.0, 1.0, 1.0), result * profileStrength, saturate(materialStrength));
}

half3 RetroPSX_ModernLighting(float3 positionWS, half3 normalWS, float materialStrength)
{
    return RetroPSX_VertexLighting(positionWS, normalize(normalWS), materialStrength);
}

half3 RetroPSXVertexLighting(float3 positionWS, half3 normalWS)
{
    return RetroPSX_VertexLighting(positionWS, normalWS, 1.0);
}

half3 RetroPSXModernLighting(float3 positionWS, half3 normalWS)
{
    return RetroPSX_ModernLighting(positionWS, normalWS, 1.0);
}

#endif
