#ifndef RETROPSX_SMOKE_INCLUDED
#define RETROPSX_SMOKE_INCLUDED

#include "RetroPSXNoise.hlsl"
#include "RetroPSXRotation.hlsl"

#define RETRO_SMOKE_MODE_PLUME 0.5
#define RETRO_SMOKE_MIN_EDGE 0.02
#define RETRO_SMOKE_HEIGHT_SCALE 4.0
#define RETRO_SMOKE_MIST_SOFTNESS 0.22
#define RETRO_SMOKE_MIST_DETAIL 0.35
#define RETRO_SMOKE_MIN_STEPS 8.0
#define RETRO_SMOKE_MAX_STEPS 24.0
#define RETRO_SMOKE_MIN_TRANSMITTANCE 0.01

struct RetroSmokeVolumeData
{
    float4 positionSlot;
    float4 halfExtentsDensity;
    float4 rotation;
    float4 colorEdge;
    float4 shape;
    float4 style;
    float4 wind;
};

#if SHADER_TARGET >= 45
StructuredBuffer<RetroSmokeVolumeData> _RetroSmokeVolumes;
#endif
int _RetroSmokeVolumeCount;
float4 _RetroSmokeAtlasParams;
TEXTURE3D(_RetroSmokeAtlas3D);
TEXTURE3D(_RetroSmokeMistAtlas);

int RetroPSX_SmokeVolumeCount()
{
#if SHADER_TARGET >= 45
    return _RetroSmokeVolumeCount;
#else
    return 0;
#endif
}

RetroSmokeVolumeData RetroPSX_SmokeVolume(int index)
{
#if SHADER_TARGET >= 45
    return _RetroSmokeVolumes[index];
#else
    return (RetroSmokeVolumeData)0;
#endif
}

float RetroPSX_SmokeBand(float value, float bands, float threshold)
{
    return bands > 0.5 ? floor(value * bands + threshold) / bands : value;
}

float RetroPSX_SmokeAtlasCell(float coordinate, float resolution)
{
    return clamp(coordinate * resolution, 0.5, resolution - 0.5);
}

float RetroPSX_SampleSmokeField(RetroSmokeVolumeData volume, float3 uvw)
{
    float slot = volume.positionSlot.w;
    if (slot < 0.0)
        return -1.0;
    bool plume = volume.shape.x > RETRO_SMOKE_MODE_PLUME;
    float atlas = plume ? _RetroSmokeAtlasParams.x : _RetroSmokeAtlasParams.z;
    float slots = plume ? _RetroSmokeAtlasParams.y : _RetroSmokeAtlasParams.w;
    float resolution = volume.shape.y;
    if (atlas < 1.0 || slots < 1.0)
        return -1.0;
    if (plume)
    {
        float3 cell = float3(
            RetroPSX_SmokeAtlasCell(uvw.x, resolution),
            RetroPSX_SmokeAtlasCell(uvw.y, resolution),
            RetroPSX_SmokeAtlasCell(uvw.z, resolution));
        float3 coordinate = float3(cell.xy / atlas, (slot * atlas + cell.z) / (atlas * slots));
        return SAMPLE_TEXTURE3D_LOD(_RetroSmokeAtlas3D, sampler_LinearClamp, coordinate, 0.0).r;
    }
    float2 flat = float2(RetroPSX_SmokeAtlasCell(uvw.x, resolution), RetroPSX_SmokeAtlasCell(uvw.z, resolution));
    float3 mistCoordinate = float3(flat / atlas, (slot + 0.5) / slots);
    return SAMPLE_TEXTURE3D_LOD(_RetroSmokeMistAtlas, sampler_LinearClamp, mistCoordinate, 0.0).r;
}

float RetroPSX_SmokeShape(RetroSmokeVolumeData volume, float3 local, float3 positionWS, float time, float threshold)
{
    float3 halfExtents = max(volume.halfExtentsDensity.xyz, 1e-4);
    float3 normalized = local / halfExtents;
    if (any(abs(normalized) > 1.0))
        return 0.0;

    float edge = max(volume.colorEdge.w, RETRO_SMOKE_MIN_EDGE);
    float3 inner = max(abs(normalized) - (1.0 - edge), 0.0) / edge;
    float3 uvw = normalized * 0.5 + 0.5;
    float height = exp(-volume.shape.z * uvw.y * RETRO_SMOKE_HEIGHT_SCALE);
    float field = RetroPSX_SampleSmokeField(volume, uvw);
    float value;
    if (volume.shape.x > RETRO_SMOKE_MODE_PLUME)
    {
        float plumeMask = 1.0 - smoothstep(0.0, 1.0, length(inner));
        value = field > 0.0 ? (1.0 - exp(-field)) * plumeMask * height : 0.0;
    }
    else
    {
        float mistMask = 1.0 - smoothstep(0.0, 1.0, length(inner.xz));
        float level = field >= 0.0 ? field : volume.style.z;
        float3 drift = (positionWS - volume.wind.xyz * time) * volume.wind.w * 2.0;
        float detail = (RetroPSX_ValueNoise3(drift) - 0.5) * RETRO_SMOKE_MIST_DETAIL * volume.style.w;
        value = smoothstep(0.0, RETRO_SMOKE_MIST_SOFTNESS, level + detail - uvw.y) * mistMask * height;
    }
    return RetroPSX_SmokeBand(saturate(value), volume.style.y, threshold);
}

float RetroPSX_SmokeDensityOf(RetroSmokeVolumeData volume, float3 positionWS, float time, float threshold)
{
    float3 local = RetroPSX_InverseRotate(volume.rotation, positionWS - volume.positionSlot.xyz);
    return volume.halfExtentsDensity.w * RetroPSX_SmokeShape(volume, local, positionWS, time, threshold);
}

float RetroPSX_SmokeDensityAt(float3 positionWS, float time, float threshold, out float3 color)
{
    float total = 0.0;
    float3 tint = 0.0;
    int count = RetroPSX_SmokeVolumeCount();
    [loop]
    for (int index = 0; index < count; index++)
    {
        RetroSmokeVolumeData volume = RetroPSX_SmokeVolume(index);
        float density = RetroPSX_SmokeDensityOf(volume, positionWS, time, threshold);
        total += density;
        tint += volume.colorEdge.rgb * density;
    }
    color = total > 1e-5 ? tint / total : 0.0;
    return total;
}

bool RetroPSX_SmokeClip(RetroSmokeVolumeData volume, float3 rayOrigin, float3 rayDirection, float maxDistance,
    out float3 localOrigin, out float3 localRay, out float entry, out float exit)
{
    float3 halfExtents = max(volume.halfExtentsDensity.xyz, 1e-4);
    localOrigin = RetroPSX_InverseRotate(volume.rotation, rayOrigin - volume.positionSlot.xyz);
    localRay = RetroPSX_InverseRotate(volume.rotation, rayDirection);
    float3 inverse = rcp(abs(localRay) > 1e-6 ? localRay : 1e-6);
    float3 negativeFace = (-halfExtents - localOrigin) * inverse;
    float3 positiveFace = (halfExtents - localOrigin) * inverse;
    float3 lower = min(negativeFace, positiveFace);
    float3 upper = max(negativeFace, positiveFace);
    entry = max(max(lower.x, lower.y), max(lower.z, 0.0));
    exit = min(min(upper.x, upper.y), min(upper.z, maxDistance));
    return exit > entry;
}

int RetroPSX_SmokeSteps(RetroSmokeVolumeData volume, float3 rayOrigin, float projection)
{
    float radius = length(volume.halfExtentsDensity.xyz);
    float distance = max(length(volume.positionSlot.xyz - rayOrigin), radius);
    float coverage = saturate(radius * projection / distance);
    return (int)round(lerp(RETRO_SMOKE_MIN_STEPS, RETRO_SMOKE_MAX_STEPS, coverage));
}

float RetroPSX_SmokeTransmittance(float3 start, float3 end, float time, int steps)
{
    float3 segment = end - start;
    float lengthWS = length(segment);
    if (lengthWS <= 1e-5 || RetroPSX_SmokeVolumeCount() == 0)
        return 1.0;
    steps = clamp(steps, (int)RETRO_SMOKE_MIN_STEPS, (int)RETRO_SMOKE_MAX_STEPS);
    float stepLength = lengthWS / steps;
    float opticalDepth = 0.0;
    float3 unused;
    [loop]
    for (int index = 0; index < steps; index++)
    {
        float3 positionWS = start + segment * ((index + 0.5) / steps);
        opticalDepth += RetroPSX_SmokeDensityAt(positionWS, time, 0.5, unused) * stepLength;
    }
    return exp(-opticalDepth);
}

float4 RetroPSX_SmokeMarchSimple(float3 rayOrigin, float3 rayDirection, float maxDistance, float time, float offset, float3 light)
{
    float3 scattering = 0.0;
    float transmittance = 1.0;
    int count = RetroPSX_SmokeVolumeCount();
    [loop]
    for (int index = 0; index < count && transmittance > RETRO_SMOKE_MIN_TRANSMITTANCE; index++)
    {
        RetroSmokeVolumeData volume = RetroPSX_SmokeVolume(index);
        float3 localOrigin;
        float3 localRay;
        float entry;
        float exit;
        if (!RetroPSX_SmokeClip(volume, rayOrigin, rayDirection, maxDistance, localOrigin, localRay, entry, exit))
            continue;
        int steps = (int)RETRO_SMOKE_MIN_STEPS;
        float stepLength = (exit - entry) / steps;
        float3 emission = volume.colorEdge.rgb + light * volume.style.x;
        [loop]
        for (int stepIndex = 0; stepIndex < steps; stepIndex++)
        {
            float distanceAlongRay = entry + (stepIndex + offset) * stepLength;
            float3 positionWS = rayOrigin + rayDirection * distanceAlongRay;
            float density = volume.halfExtentsDensity.w * RetroPSX_SmokeShape(volume, localOrigin + localRay * distanceAlongRay, positionWS, time, offset);
            if (density <= 1e-5)
                continue;
            float stepTransmittance = exp(-density * stepLength);
            scattering += transmittance * (1.0 - stepTransmittance) * emission;
            transmittance *= stepTransmittance;
            if (transmittance < RETRO_SMOKE_MIN_TRANSMITTANCE)
                break;
        }
    }
    return float4(scattering, transmittance);
}

#endif
