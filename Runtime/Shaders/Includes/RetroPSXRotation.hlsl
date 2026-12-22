#ifndef RETROPSX_ROTATION_INCLUDED
#define RETROPSX_ROTATION_INCLUDED

float3 RetroPSX_Rotate(float4 rotation, float3 value)
{
    float3 inner = cross(rotation.xyz, value) + rotation.w * value;
    return value + 2.0 * cross(rotation.xyz, inner);
}

float3 RetroPSX_InverseRotate(float4 rotation, float3 value)
{
    return RetroPSX_Rotate(float4(-rotation.xyz, rotation.w), value);
}

#endif
