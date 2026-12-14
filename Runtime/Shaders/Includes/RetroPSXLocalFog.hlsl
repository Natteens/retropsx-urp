#ifndef RETROPSX_LOCAL_FOG_INCLUDED
#define RETROPSX_LOCAL_FOG_INCLUDED

#include "RetroPSXNoise.hlsl"

#define RETRO_LOCAL_FOG_WIDTH 32
#define RETRO_LOCAL_FOG_HEIGHT 16
#define RETRO_LOCAL_FOG_DEPTH 32
#define RETRO_LOCAL_FOG_SLOTS 16
#define RETRO_LOCAL_FOG_CONTRAST 2.8
#define RETRO_LOCAL_FOG_WARP_SCALE 0.5
#define RETRO_LOCAL_FOG_WARP_STRENGTH 0.9

struct RetroLocalFogVolumeData
{
    float4 positionRadius;
    float4 halfExtentsDensity;
    float4 rotation;
    float4 colorEdge;
    float4 noiseParams;
    float4 windFade;
    float4 motion;
    float4 state;
};

float3 RetroPSX_Rotate(float4 rotation, float3 value)
{
    float3 inner = cross(rotation.xyz, value) + rotation.w * value;
    return value + 2.0 * cross(rotation.xyz, inner);
}

float3 RetroPSX_InverseRotate(float4 rotation, float3 value)
{
    return RetroPSX_Rotate(float4(-rotation.xyz, rotation.w), value);
}

float RetroPSX_LocalBillow(RetroLocalFogVolumeData volume, float3 positionWS, float time)
{
    float3 drift = volume.windFade.xyz * time;
    float scale = volume.noiseParams.x;
    float3 p = (positionWS - drift) * scale;
    float3 q = p * RETRO_LOCAL_FOG_WARP_SCALE - drift * scale;
    float3 warp = float3(RetroPSX_ValueNoise3(q), RetroPSX_ValueNoise3(q + 31.7), RetroPSX_ValueNoise3(q + 67.3)) - 0.5;
    float billow = RetroPSX_Fbm3(p + warp * RETRO_LOCAL_FOG_WARP_STRENGTH);
    return max(0.0, 1.0 + (billow - 0.5) * RETRO_LOCAL_FOG_CONTRAST * volume.noiseParams.y);
}

float3 RetroPSX_LocalFogAtlasUV(float3 uvw, float slot)
{
    float depth = clamp(uvw.z * RETRO_LOCAL_FOG_DEPTH, 0.5, RETRO_LOCAL_FOG_DEPTH - 0.5);
    return float3(uvw.xy, (slot * RETRO_LOCAL_FOG_DEPTH + depth) / (RETRO_LOCAL_FOG_DEPTH * RETRO_LOCAL_FOG_SLOTS));
}

#endif
