#ifndef RETROPSX_SMOKE_NODES_INCLUDED
#define RETROPSX_SMOKE_NODES_INCLUDED

#include "ShaderApiReflectionSupport.hlsl"
#include "../Includes/RetroPSXSmoke.hlsl"

///<funchints>
///    <sg:ProviderKey>RetroPSX.Smoke.Density</sg:ProviderKey>
///    <sg:DisplayName>Retro Smoke Density</sg:DisplayName>
///    <sg:SearchCategory>RetroPSX/Smoke</sg:SearchCategory>
///    <sg:SearchName>Retro Smoke Density</sg:SearchName>
///    <sg:SearchTerms>RetroPSX, Smoke, Mist, Fog, Density</sg:SearchTerms>
///    <sg:ReturnDisplayName>Density</sg:ReturnDisplayName>
///</funchints>
///<paramhints name = "positionWS">
///     <Position />
///     <Default>AbsoluteWorld</Default>
///</paramhints>
///<paramhints name = "threshold">
///     <sg:Default>0.5</sg:Default>
///     <sg:Range>0, 1</sg:Range>
///</paramhints>
UNITY_EXPORT_REFLECTION
float RetroSmokeDensity(float3 positionWS, float time, float threshold, out float3 color)
{
    return RetroPSX_SmokeDensityAt(positionWS, time, threshold, color);
}

///<funchints>
///    <sg:ProviderKey>RetroPSX.Smoke.Sample</sg:ProviderKey>
///    <sg:DisplayName>Retro Smoke Sample</sg:DisplayName>
///    <sg:SearchCategory>RetroPSX/Smoke</sg:SearchCategory>
///    <sg:SearchName>Retro Smoke Sample</sg:SearchName>
///    <sg:SearchTerms>RetroPSX, Smoke, Volume, Sample</sg:SearchTerms>
///    <sg:ReturnDisplayName>Density</sg:ReturnDisplayName>
///</funchints>
///<paramhints name = "positionWS">
///     <Position />
///     <Default>AbsoluteWorld</Default>
///</paramhints>
///<paramhints name = "threshold">
///     <sg:Default>0.5</sg:Default>
///     <sg:Range>0, 1</sg:Range>
///</paramhints>
UNITY_EXPORT_REFLECTION
float RetroSmokeSample(float volumeIndex, float3 positionWS, float time, float threshold, out float3 color)
{
    int index = (int)volumeIndex;
    color = 0.0;
    if (index < 0 || index >= RetroPSX_SmokeVolumeCount())
        return 0.0;
    RetroSmokeVolumeData volume = RetroPSX_SmokeVolume(index);
    color = volume.colorEdge.rgb;
    return RetroPSX_SmokeDensityOf(volume, positionWS, time, threshold);
}

///<funchints>
///    <sg:ProviderKey>RetroPSX.Smoke.March</sg:ProviderKey>
///    <sg:DisplayName>Retro Smoke March</sg:DisplayName>
///    <sg:SearchCategory>RetroPSX/Smoke</sg:SearchCategory>
///    <sg:SearchName>Retro Smoke March</sg:SearchName>
///    <sg:SearchTerms>RetroPSX, Smoke, Raymarch, Volume</sg:SearchTerms>
///    <sg:ReturnDisplayName>Scattering</sg:ReturnDisplayName>
///</funchints>
///<paramhints name = "maxDistance">
///     <sg:Default>50</sg:Default>
///</paramhints>
///<paramhints name = "light">
///     <sg:Color />
///     <sg:Default>1,1,1</sg:Default>
///</paramhints>
UNITY_EXPORT_REFLECTION
float3 RetroSmokeMarch(float3 rayOrigin, float3 rayDirection, float maxDistance, float time, float2 pixel, float3 light, out float transmittance)
{
    float offset = RetroPSX_Bayer4(int2(floor(pixel)));
    float4 result = RetroPSX_SmokeMarchSimple(rayOrigin, normalize(rayDirection), maxDistance, time, offset, light);
    transmittance = result.a;
    return result.rgb;
}

///<funchints>
///    <sg:ProviderKey>RetroPSX.Smoke.Transmittance</sg:ProviderKey>
///    <sg:DisplayName>Retro Smoke Transmittance</sg:DisplayName>
///    <sg:SearchCategory>RetroPSX/Smoke</sg:SearchCategory>
///    <sg:SearchName>Retro Smoke Transmittance</sg:SearchName>
///    <sg:SearchTerms>RetroPSX, Smoke, Shadow, Transmittance, Occlusion</sg:SearchTerms>
///    <sg:ReturnDisplayName>Transmittance</sg:ReturnDisplayName>
///</funchints>
///<paramhints name = "steps">
///     <sg:Default>8</sg:Default>
///     <sg:Range>8, 24</sg:Range>
///</paramhints>
UNITY_EXPORT_REFLECTION
float RetroSmokeTransmittance(float3 start, float3 end, float time, float steps)
{
    return RetroPSX_SmokeTransmittance(start, end, time, (int)steps);
}

///<funchints>
///    <sg:ProviderKey>RetroPSX.Smoke.Bayer4</sg:ProviderKey>
///    <sg:DisplayName>Retro PSX Bayer 4x4</sg:DisplayName>
///    <sg:SearchCategory>RetroPSX/Smoke</sg:SearchCategory>
///    <sg:SearchName>Retro PSX Bayer 4x4</sg:SearchName>
///    <sg:SearchTerms>RetroPSX, Bayer, Dither, Ordered, Threshold</sg:SearchTerms>
///    <sg:ReturnDisplayName>Threshold</sg:ReturnDisplayName>
///</funchints>
UNITY_EXPORT_REFLECTION
float RetroPSXBayer4(float2 pixel)
{
    return RetroPSX_Bayer4(int2(floor(pixel)));
}

///<funchints>
///    <sg:ProviderKey>RetroPSX.Smoke.Apply</sg:ProviderKey>
///    <sg:DisplayName>Retro Smoke Apply</sg:DisplayName>
///    <sg:SearchCategory>RetroPSX/Smoke</sg:SearchCategory>
///    <sg:SearchName>Retro Smoke Apply</sg:SearchName>
///    <sg:SearchTerms>RetroPSX, Smoke, Composite, Apply</sg:SearchTerms>
///    <sg:ReturnDisplayName>Color</sg:ReturnDisplayName>
///</funchints>
///<paramhints name = "color">
///     <sg:Color />
///</paramhints>
///<paramhints name = "transmittance">
///     <sg:Default>1</sg:Default>
///     <sg:Range>0, 1</sg:Range>
///</paramhints>
UNITY_EXPORT_REFLECTION
float3 RetroSmokeApply(float3 color, float3 scattering, float transmittance)
{
    return color * saturate(transmittance) + scattering;
}

#endif
