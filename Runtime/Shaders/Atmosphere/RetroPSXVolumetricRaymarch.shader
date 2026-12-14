Shader "Hidden/RetroPSX/VolumetricRaymarch"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            Name "Raymarch"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "../Includes/RetroPSXCore.hlsl"
            #include "../Includes/RetroPSXNoise.hlsl"
            #include "../Includes/RetroPSXShadows.hlsl"
            #include "../Includes/RetroPSXFog.hlsl"
            #include "../Includes/RetroPSXLocalFog.hlsl"

            #define RETRO_FOUR_PI 12.56637
            #define RETRO_MAX_ANISOTROPY 0.8
            #define RETRO_MIN_TRANSMITTANCE 0.01
            #define RETRO_FOG_EDGE_CELLS 2.0
            #define RETRO_FOG_SKY_DISTANCE 10000.0
            #define RETRO_LIGHT_POINT 0
            #define RETRO_LIGHT_SPOT 1
            #define RETRO_LIGHT_SHAFT 2
            #define RETRO_DEBUG_LIGHT_VISIBILITY 10
            #define RETRO_LOCAL_FOG_STEPS 24
            #define RETRO_LOCAL_FOG_HEIGHT_SCALE 4.0
            #define RETRO_MIN_SURFACE_FADE 0.001
            #define RETRO_MIN_EDGE_FALLOFF 0.02
            #define RETRO_BEAM_GRADIENT_SAMPLES 32.0

            struct RetroVolumetricLightData
            {
                float4 positionRange;
                float4 directionAngle;
                float4 colorDensity;
                float4 parameters;
                float4 patternTransform;
                float4 patternParams;
                float4 patternExtra;
                float4 stylization;
                float4 shaftShape;
                float4 gradient;
                float4 extra;
                float4 right;
            };

            float4 _RetroVolumeParams0;
            float4 _RetroVolumeParams1;
            float4 _RetroVolumeParams2;
            float4 _RetroVolumeParams3;
            float4 _RetroVolumeTexelSize;
            float4 _RetroSunParams;
            half4 _RetroDirectionalVolumeTint;
            half4 _RetroVolumeAmbient;
            float4 _RetroPSXMainLightDirection;
            half4 _RetroPSXMainLightColor;
            float4 _RetroFogVolumeParams0;
            float4 _RetroFogVolumeParams1;
            half4 _RetroFogVolumeColor;
            float4 _RetroFogGridOrigin;
            float4 _RetroFogGridSize;
            float4 _RetroFogGridAnchor;
            int _RetroLocalLightCount;
            StructuredBuffer<RetroVolumetricLightData> _RetroVolumetricLights;
            int _RetroLocalFogVolumeCount;
            StructuredBuffer<RetroLocalFogVolumeData> _RetroLocalFogVolumes;
            TEXTURE3D(_RetroFogField);
            TEXTURE3D(_RetroLocalFogField);
            float4 _RetroLocalFogParams;
            TEXTURE2D(_RetroBeamGradients);
            TEXTURE2D(_RetroPattern0); SAMPLER(sampler_RetroPattern0);
            TEXTURE2D(_RetroPattern1); SAMPLER(sampler_RetroPattern1);
            TEXTURE2D(_RetroPattern2); SAMPLER(sampler_RetroPattern2);
            TEXTURE2D(_RetroPattern3); SAMPLER(sampler_RetroPattern3);

            float2 VolumeDepthUV(float2 volumePixel)
            {
                return (floor((volumePixel + 0.5) * _ScreenSize.xy * _RetroVolumeTexelSize.xy - 0.25) + 0.5) * _ScreenSize.zw;
            }

            float PhaseHG(float cosine, float g)
            {
                g = clamp(g, -RETRO_MAX_ANISOTROPY, RETRO_MAX_ANISOTROPY);
                cosine = clamp(cosine, -1.0, 1.0);
                float g2 = g * g;
                float phaseBase = max(1.0 + g2 - 2.0 * g * cosine, 1e-4);
                return (1.0 - g2) / max(RETRO_FOUR_PI * pow(phaseBase, 1.5), 1e-4);
            }

            float4 BeamGradient(float row, float t)
            {
                float u = (0.5 + saturate(t) * (RETRO_BEAM_GRADIENT_SAMPLES - 1.0)) / RETRO_BEAM_GRADIENT_SAMPLES;
                return SAMPLE_TEXTURE2D_LOD(_RetroBeamGradients, sampler_LinearClamp, float2(u, row), 0.0);
            }

            float FogHeight(float y)
            {
                return exp(-_RetroFogVolumeParams0.z * max(y - _RetroFogVolumeParams0.y, 0.0));
            }

            float2 FogFieldSample(float3 positionWS)
            {
                float2 analytic = float2(FogHeight(positionWS.y), 1.0);
                if (_RetroFogGridSize.w < 0.5)
                    return analytic;
                float cell = _RetroFogGridOrigin.w;
                float3 margin = _RetroFogGridSize.xyz * cell * 0.5 - cell - abs(positionWS - _RetroFogGridAnchor.xyz);
                float blend = saturate(min(margin.x, min(margin.y, margin.z)) / (RETRO_FOG_EDGE_CELLS * cell));
                if (blend <= 0.0)
                    return analytic;
                float3 uvw = (positionWS - _RetroFogGridOrigin.xyz) / (_RetroFogGridSize.xyz * cell);
                float2 field = SAMPLE_TEXTURE3D_LOD(_RetroFogField, sampler_LinearClamp, uvw, 0.0).rg;
                return lerp(analytic, field, blend);
            }

            float FogOpticalDepth(float3 start, float3 end)
            {
                float segment = length(end - start);
                float heightDelta = (end.y - start.y) * _RetroFogVolumeParams0.z;
                float startHeight = FogHeight(start.y);
                float endHeight = FogHeight(end.y);
                float average = abs(heightDelta) > 1e-3 ? (startHeight - endHeight) / heightDelta : 0.5 * (startHeight + endHeight);
                return _RetroFogVolumeParams0.x * segment * max(average, 0.0);
            }

            float SamplePatternTexture(int slot, float2 uv)
            {
                float value = 1.0;
                if (slot == 0)
                    value = SAMPLE_TEXTURE2D_LOD(_RetroPattern0, sampler_RetroPattern0, uv, 0.0).r;
                else if (slot == 1)
                    value = SAMPLE_TEXTURE2D_LOD(_RetroPattern1, sampler_RetroPattern1, uv, 0.0).r;
                else if (slot == 2)
                    value = SAMPLE_TEXTURE2D_LOD(_RetroPattern2, sampler_RetroPattern2, uv, 0.0).r;
                else if (slot == 3)
                    value = SAMPLE_TEXTURE2D_LOD(_RetroPattern3, sampler_RetroPattern3, uv, 0.0).r;
                return value;
            }

            float Pattern(RetroVolumetricLightData light, float3 positionWS, float3 relative)
            {
                int type = (int)light.parameters.z;
                if (type == 0)
                    return 1.0;

                float range = light.positionRange.w;
                float3 direction = light.directionAngle.xyz;
                float2 uv;
                if (light.patternExtra.y < 0.5)
                    uv = positionWS.xz;
                else
                {
                    float3 referenceUp = abs(direction.y) > 0.95 ? float3(1, 0, 0) : float3(0, 1, 0);
                    float3 right = normalize(cross(referenceUp, direction));
                    float3 up = cross(direction, right);
                    uv = float2(dot(relative, right), dot(relative, up)) / max(range, 1e-3) + 0.5;
                }
                uv = uv * light.patternTransform.xy + light.patternTransform.zw;
                uv += (float2(RetroPSX_Hash12(positionWS.xy), RetroPSX_Hash12(positionWS.zy)) - 0.5) * light.parameters.w * 0.08;
                float angle = light.patternParams.x;
                float2 centered = uv - 0.5;
                float sine = sin(angle);
                float cosine = cos(angle);
                uv = float2(centered.x * cosine - centered.y * sine, centered.x * sine + centered.y * cosine) + 0.5;

                float value = 1.0;
                if (type == 1) value = 0.5 + 0.5 * sin(uv.x * TWO_PI);
                else if (type == 2) value = fmod(floor(uv.x * 8.0) + floor(uv.y * 8.0), 2.0);
                else if (type == 3) value = saturate(1.0 - length(uv - 0.5) * 2.0);
                else if (type == 4) value = RetroPSX_Hash12(floor(uv * 64.0));
                else if (type == 5) value = SamplePatternTexture((int)light.extra.w, uv);

                value = pow(saturate(value), max(light.patternParams.y, 0.01));
                value = smoothstep(light.patternParams.z - light.patternParams.w, light.patternParams.z + light.patternParams.w, value);
                if (light.patternExtra.x > 0.5) value = 1.0 - value;
                return value;
            }

            bool Blinked(RetroVolumetricLightData light)
            {
                return light.patternExtra.z > 0.0 && frac(_Time.y * light.patternExtra.z) > light.patternExtra.w;
            }

            half4 LocalShadowParams(RetroVolumetricLightData light)
            {
                if (light.stylization.w < 0.5)
                    return half4(0.0, 0.0, 0.0, -2.0);
                return light.stylization.z >= 0.0 ? GetRetroPSXAdditionalLightShadowParams((int)light.stylization.z) : half4(0.0, 0.0, 0.0, -1.0);
            }

            float LocalShadow(float3 positionWS, float3 relative, half4 shadowParams)
            {
                if (shadowParams.w < -1.5) return 1.0;
                if (shadowParams.w < 0.0) return 0.0;
                return SampleRetroPSXAdditionalLightShadow(positionWS, SafeNormalize(-relative), shadowParams);
            }

            bool ClipShaft(float3 origin, float3 ray, float4 cone, inout float entry, inout float exit)
            {
                float sphereCenter = -dot(origin, ray);
                float3 closest = origin + sphereCenter * ray;
                float radiusSquared = 1.0 - dot(closest, closest);
                if (radiusSquared <= 0.0) return false;

                float radius = sqrt(radiusSquared);
                entry = max(entry, sphereCenter - radius);
                exit = min(exit, sphereCenter + radius);
                if (exit <= entry) return false;

                origin += entry * ray;
                float interval = exit - entry;
                float height = dot(origin, cone.xyz);
                float slope = dot(ray, cone.xyz);
                float lower = 0.0;
                float upper = interval;
                if (height < 0.0)
                {
                    if (height + slope * interval <= 0.0) return false;
                    lower = -height / slope;
                }
                else if (height + slope * interval < 0.0)
                    upper = -height / slope;

                float cosineSquared = cone.w * cone.w;
                float a = slope * slope - cosineSquared;
                float b = height * slope - cosineSquared * dot(origin, ray);
                float c = height * height - cosineSquared * dot(origin, origin);
                float discriminant = b * b - a * c;
                if (abs(a) < 1e-7)
                {
                    if (abs(b) > 1e-7)
                    {
                        float root = -c / (2.0 * b);
                        if (height + slope * root >= 0.0)
                        {
                            if (b > 0.0) lower = max(lower, root);
                            else upper = min(upper, root);
                        }
                    }
                }
                else if (discriminant > 0.0)
                {
                    float q = -b - (b >= 0.0 ? 1.0 : -1.0) * sqrt(discriminant);
                    float first = q / a;
                    float second = c / q;
                    if (height + slope * first >= 0.0)
                    {
                        if (b >= 0.0) upper = min(upper, first);
                        else lower = max(lower, first);
                    }
                    if (height + slope * second >= 0.0)
                    {
                        if (b >= 0.0) lower = max(lower, second);
                        else upper = min(upper, second);
                    }
                }

                if (upper <= lower) return false;
                float3 midpoint = origin + (0.5 * (lower + upper)) * ray;
                if (dot(midpoint, cone.xyz) < cone.w * length(midpoint)) return false;
                exit = entry + upper;
                entry += lower;
                return true;
            }

            bool ClipShaftPlane(float3 origin, float3 ray, float3 plane, inout float entry, inout float exit)
            {
                float height = dot(origin, plane);
                float slope = dot(ray, plane);
                float atEntry = height + entry * slope;
                float atExit = height + exit * slope;
                if (atEntry <= 0.0 && atExit <= 0.0) return true;
                if (atEntry >= 0.0 && atExit >= 0.0) return false;
                if (atEntry > 0.0) entry = -height / slope;
                else exit = -height / slope;
                return exit > entry;
            }

            float3 MarchShaft(int index, RetroVolumetricLightData light, float3 rayOrigin, float3 ray, float nearDistance, float farDistance,
                int steps, float rayOffset, inout float visibilitySum, inout float visibilityWeight)
            {
                float4 source = light.positionRange;
                float4 lightColor = light.colorDensity;
                if (light.shaftShape.w < 0.5 || source.w <= 1e-4 || lightColor.w <= 0.0 || !any(lightColor.rgb > 0.0) || Blinked(light))
                    return 0.0;

                float4 cone = light.directionAngle;
                float entry = nearDistance / source.w;
                float exit = farDistance / source.w;
                float3 localOrigin = (rayOrigin - source.xyz) / source.w;
                if (!ClipShaft(localOrigin, ray, cone, entry, exit))
                    return 0.0;

                float tangent = sqrt(max(0.0, 1.0 - cone.w * cone.w)) / max(cone.w, 1e-4);
                float4 facet = light.right;
                float3 up = cross(cone.xyz, facet.xyz);
                float apothem = lerp(1.0, 0.70710678, facet.w);
                if (facet.w > 0.0)
                {
                    float3 inset = tangent * apothem * cone.xyz;
                    if (!ClipShaftPlane(localOrigin, ray,  facet.xyz - inset, entry, exit) ||
                        !ClipShaftPlane(localOrigin, ray, -facet.xyz - inset, entry, exit) ||
                        !ClipShaftPlane(localOrigin, ray,  up - inset, entry, exit) ||
                        !ClipShaftPlane(localOrigin, ray, -up - inset, entry, exit))
                        return 0.0;
                }

                half4 shadowParams = LocalShadowParams(light);
                if (shadowParams.w >= -1.5 && shadowParams.w < 0.0) return 0.0;
                float4 shape = light.shaftShape;
                float gradientRow = light.gradient.x;
                bool rangeRelative = light.gradient.y > 0.5;
                float extinction = lightColor.w * (rangeRelative ? rcp(source.w) : 0.045);
                float stepLength = (exit - entry) * source.w / steps;
                float distanceAlongRay = entry * source.w + rayOffset * stepLength;
                float sharpness = light.stylization.x;
                float patternStrength = light.stylization.y;
                bool debugLight = _RetroPSXDebugMode == RETRO_DEBUG_LIGHT_VISIBILITY && index == (int)round(_RetroVolumeParams3.z);
                float throughput = 1.0;
                float3 integral = 0.0;

                [loop]
                for (int sampleIndex = 0; sampleIndex < steps; sampleIndex++, distanceAlongRay += stepLength)
                {
                    float3 positionWS = rayOrigin + distanceAlongRay * ray;
                    float3 relative = positionWS - source.xyz;
                    float distance01 = saturate(length(relative) / source.w);
                    float axial = dot(relative, cone.xyz);
                    float axial01 = saturate(axial / source.w);
                    float radius = max(axial * tangent, 1e-6);
                    float radial = length(relative - axial * cone.xyz) / radius;
                    if (facet.w > 0.0)
                        radial = max(radial, max(abs(dot(relative, facet.xyz)), abs(dot(relative, up))) / (radius * apothem));
                    radial = saturate(radial);
                    float edge = 1.0 - smoothstep(1.0 - light.parameters.y, 1.0, radial);
                    float falloffPosition = rangeRelative ? axial01 : distance01;
                    float falloff = sharpness > 0.0 ? pow(abs(1.0 - falloffPosition), sharpness) : 1.0;
                    if (shape.y > 0.0) falloff *= smoothstep(0.0, shape.y, falloffPosition);
                    if (shape.z > 0.0) falloff *= smoothstep(0.0, shape.z, 1.0 - distance01);
                    float attenuation = edge * falloff * (1.0 - radial * shape.x);
                    if (attenuation <= 1e-4) continue;

                    float4 tint = BeamGradient(gradientRow, axial01);
                    attenuation *= tint.a * lerp(1.0, Pattern(light, positionWS, relative), patternStrength);
                    attenuation *= FogFieldSample(positionWS).y;
                    float opacity = 1.0 - exp(-extinction * attenuation * stepLength);
                    float weight = throughput * opacity;
                    float visibility = LocalShadow(positionWS, relative, shadowParams);
                    if (debugLight)
                    {
                        visibilitySum += visibility * weight;
                        visibilityWeight += weight;
                    }
                    integral += tint.rgb * (weight * visibility * exp(-FogOpticalDepth(rayOrigin, positionWS)));
                    throughput *= 1.0 - opacity;
                    if (throughput < RETRO_MIN_TRANSMITTANCE) break;
                }
                return lightColor.rgb * integral * _RetroVolumeParams1.y;
            }

            void LocalLights(float3 positionWS, float stepLength, float density, out float3 beam, out float3 fogLight,
                inout float visibilitySum, inout float visibilityWeight)
            {
                beam = 0.0;
                fogLight = 0.0;
                [loop]
                for (int lightIndex = 0; lightIndex < _RetroLocalLightCount; lightIndex++)
                {
                    RetroVolumetricLightData light = _RetroVolumetricLights[lightIndex];
                    if (Blinked(light)) continue;
                    bool shaft = light.parameters.x > RETRO_LIGHT_SPOT + 0.5;
                    bool ownBeam = !shaft && light.shaftShape.w > 0.5;
                    float3 relative = positionWS - light.positionRange.xyz;
                    float distanceToLight = length(relative);
                    float range = light.positionRange.w;
                    if (distanceToLight >= range) continue;
                    float attenuation = saturate(1.0 - distanceToLight / max(range, 1e-3));
                    bool spot = light.parameters.x > RETRO_LIGHT_POINT + 0.5;
                    attenuation = pow(attenuation, max(light.stylization.x, 0.25) + (spot ? 0.0 : 1.0));
                    if (spot)
                    {
                        float cone = dot(relative / max(distanceToLight, 1e-4), light.directionAngle.xyz);
                        float outer = light.directionAngle.w;
                        attenuation *= smoothstep(outer, min(1.0, outer + light.parameters.y), cone);
                    }
                    attenuation *= lerp(1.0, Pattern(light, positionWS, relative), light.stylization.y);
                    if (attenuation <= 1e-4)
                        continue;
                    float shadowVisibility = LocalShadow(positionWS, relative, LocalShadowParams(light));
                    float4 tint = BeamGradient(light.gradient.x, distanceToLight / max(range, 1e-3));
                    float3 received = light.colorDensity.rgb * tint.rgb * (attenuation * shadowVisibility * tint.a);
                    fogLight += received;
                    if (!ownBeam)
                        continue;
                    if (_RetroPSXDebugMode == RETRO_DEBUG_LIGHT_VISIBILITY && lightIndex == (int)round(_RetroVolumeParams3.z))
                    {
                        float debugWeight = attenuation * density * stepLength;
                        visibilitySum += shadowVisibility * debugWeight;
                        visibilityWeight += debugWeight;
                    }
                    beam += received * light.colorDensity.w;
                }
            }

            float LocalFogDensity(RetroLocalFogVolumeData volume, float3 local, float3 halfExtents, float3 positionWS)
            {
                float edge = max(volume.colorEdge.w, RETRO_MIN_EDGE_FALLOFF);
                float3 inner = max(abs(local) / halfExtents - (1.0 - edge), 0.0) / edge;
                float mask = 1.0 - smoothstep(0.0, 1.0, length(inner));
                float height01 = saturate(0.5 + 0.5 * local.y / halfExtents.y);
                mask *= exp(-volume.noiseParams.z * height01 * RETRO_LOCAL_FOG_HEIGHT_SCALE);
                if (mask <= 1e-4)
                    return 0.0;

                float slot = volume.motion.w;
                float billow = slot >= 0.0
                    ? SAMPLE_TEXTURE3D_LOD(_RetroLocalFogField, sampler_LinearClamp, RetroPSX_LocalFogAtlasUV(local / halfExtents * 0.5 + 0.5, slot), 0.0).r
                    : RetroPSX_LocalBillow(volume, positionWS, _RetroLocalFogParams.z);
                float shaped = mask * billow - (1.0 - mask) * volume.noiseParams.y;
                return volume.halfExtentsDensity.w * saturate(shaped);
            }

            float3 MarchLocalFogVolumes(float3 rayOrigin, float3 rayDirection, float sceneDistance, float phase, half3 sunColor,
                float rayOffset, float globalTransmittance, inout float3 globalScattering, inout float localTransmittance)
            {
                float3 scattering = 0.0;
                float unusedSum = 0.0;
                float unusedWeight = 0.0;
                [loop]
                for (int index = 0; index < _RetroLocalFogVolumeCount; index++)
                {
                    RetroLocalFogVolumeData volume = _RetroLocalFogVolumes[index];
                    float3 halfExtents = max(volume.halfExtentsDensity.xyz, 1e-4);
                    float3 localOrigin = RetroPSX_InverseRotate(volume.rotation, rayOrigin - volume.positionRadius.xyz);
                    float3 localRay = RetroPSX_InverseRotate(volume.rotation, rayDirection);
                    float3 inverse = rcp(abs(localRay) > 1e-6 ? localRay : 1e-6);
                    float3 negativeFace = (-halfExtents - localOrigin) * inverse;
                    float3 positiveFace = (halfExtents - localOrigin) * inverse;
                    float3 lower = min(negativeFace, positiveFace);
                    float3 upper = max(negativeFace, positiveFace);
                    float entry = max(max(lower.x, lower.y), max(lower.z, 0.0));
                    float exit = min(min(upper.x, upper.y), min(upper.z, sceneDistance));
                    if (exit <= entry)
                        continue;

                    float stepLength = (exit - entry) / RETRO_LOCAL_FOG_STEPS;
                    float surfaceFade = max(volume.windFade.w, RETRO_MIN_SURFACE_FADE);
                    float transmittance = 1.0;
                    float3 integral = 0.0;
                    [loop]
                    for (int stepIndex = 0; stepIndex < RETRO_LOCAL_FOG_STEPS; stepIndex++)
                    {
                        float distanceAlongRay = entry + (stepIndex + rayOffset) * stepLength;
                        float3 positionWS = rayOrigin + rayDirection * distanceAlongRay;
                        float density = LocalFogDensity(volume, localOrigin + localRay * distanceAlongRay, halfExtents, positionWS);
                        density *= saturate((sceneDistance - distanceAlongRay) / surfaceFade);
                        if (density <= 1e-5)
                            continue;

                        float mainShadow = SampleRetroPSXMainLightVolumeShadow(positionWS, _RetroSunParams.z);
                        float3 beam = 0.0;
                        float3 fogLight = 0.0;
                        if (_RetroLocalLightCount > 0)
                            LocalLights(positionWS, stepLength, 0.0, beam, fogLight, unusedSum, unusedWeight);
                        float3 emission = volume.colorEdge.rgb + volume.noiseParams.w * (sunColor * (phase * mainShadow) + fogLight);
                        emission = RetroPSX_ApplyFog(emission, RetroPSX_GetFogFactor(positionWS), 1.0);
                        float stepTransmittance = exp(-density * stepLength);
                        integral += transmittance * (1.0 - stepTransmittance) * emission * exp(-FogOpticalDepth(rayOrigin, positionWS));
                        transmittance *= stepTransmittance;
                        if (transmittance < RETRO_MIN_TRANSMITTANCE)
                            break;
                    }
                    float frontTransmittance = exp(-FogOpticalDepth(rayOrigin, rayOrigin + rayDirection * entry));
                    float front = saturate((1.0 - frontTransmittance) / max(1.0 - globalTransmittance, 1e-4));
                    globalScattering *= lerp(transmittance, 1.0, front);
                    scattering += integral * localTransmittance;
                    localTransmittance *= transmittance;
                }
                return scattering;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = VolumeDepthUV(floor(input.texcoord * _RetroVolumeTexelSize.zw));
                float rawDepth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    float deviceDepth = rawDepth;
                    float nearDepth = 1.0;
                    bool opaque = rawDepth > 0.0;
                #else
                    float deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
                    float nearDepth = UNITY_NEAR_CLIP_VALUE;
                    bool opaque = rawDepth < 1.0;
                #endif
                bool fogEnabled = _RetroFogVolumeParams1.w > 0.5;
                bool hasVolumetrics = _RetroVolumeParams0.x > 0.0 || _RetroSunParams.w > 0.0 || _RetroLocalLightCount > 0 || _RetroLocalFogVolumeCount > 0;
                if (!opaque && !fogEnabled && !hasVolumetrics)
                    return half4(0.0, 0.0, 0.0, 1.0);

                float3 nearWS = ComputeWorldSpacePosition(uv, nearDepth, UNITY_MATRIX_I_VP);
                float3 rayOrigin = unity_OrthoParams.w > 0.5 ? nearWS : _WorldSpaceCameraPos;
                float3 rayDirection = SafeNormalize(ComputeWorldSpacePosition(uv, UNITY_RAW_FAR_CLIP_VALUE, UNITY_MATRIX_I_VP) - rayOrigin);
                float sceneDistance = opaque
                    ? length(ComputeWorldSpacePosition(uv, deviceDepth, UNITY_MATRIX_I_VP) - rayOrigin) - _RetroVolumeParams3.x
                    : RETRO_FOG_SKY_DISTANCE;
                if (!isfinite(sceneDistance) || any(!isfinite(rayDirection)))
                    return half4(0.0, 0.0, 0.0, 1.0);
                sceneDistance = max(sceneDistance, 0.0);

                float rayLength = min(sceneDistance, _RetroVolumeParams3.w);
                int steps = max(1, (int)_RetroVolumeParams2.x);
                float stepLength = rayLength / steps;
                float rayOffset = 0.5 + (RetroPSX_InterleavedGradient(floor(input.positionCS.xy)) - 0.5) * _RetroVolumeParams2.y;

                float volumeDensity = _RetroVolumeParams0.x;
                float shaftDensity = _RetroSunParams.w;
                float fogDensity = fogEnabled ? _RetroFogVolumeParams0.x * (opaque ? 1.0 : _RetroFogVolumeParams1.z) : 0.0;
                bool stylizedSun = _RetroSunParams.x > 0.5;
                bool sampleSun = _RetroVolumeParams1.w > 1e-4 || shaftDensity > 0.0 || _RetroFogVolumeParams0.w > 0.0;
                float phase = PhaseHG(dot(rayDirection, SafeNormalize(_RetroPSXMainLightDirection.xyz)), _RetroVolumeParams1.z);
                half3 sunColor = _RetroPSXMainLightColor.rgb * _RetroDirectionalVolumeTint.rgb;

                float transmittance = 1.0;
                float3 scattering = 0.0;
                float visibilitySum = 0.0;
                float visibilityWeight = 0.0;
                float sunIntegral = 0.0;
                float atmosphereIntegral = 0.0;
                float shaftThroughput = 1.0;
                float shaftIntegral = 0.0;
                float shadowedLength = 0.0;

                [loop]
                for (int stepIndex = 0; stepIndex < steps && rayLength > 0.0 && (volumeDensity > 0.0 || shaftDensity > 0.0 || fogDensity > 0.0); stepIndex++)
                {
                    float distanceAlongRay = (stepIndex + rayOffset) * stepLength;
                    float3 positionWS = rayOrigin + rayDirection * distanceAlongRay;
                    float marchedLength = stepIndex * stepLength;

                    float volume = distanceAlongRay <= _RetroVolumeParams0.y
                        ? volumeDensity * exp(-max(0.0, positionWS.y - _RetroVolumeParams0.z) * _RetroVolumeParams0.w)
                        : 0.0;
                    if (_RetroVolumeParams2.w > 0.0)
                        volume *= smoothstep(0.0, _RetroVolumeParams2.w, distanceAlongRay);

                    float2 field = fogDensity > 0.0 ? FogFieldSample(positionWS) : float2(0.0, 1.0);
                    float fog = fogDensity * field.x;
                    if (_RetroFogVolumeParams1.x > 0.0)
                        fog *= smoothstep(0.0, _RetroFogVolumeParams1.x, distanceAlongRay);
                    float lightMask = field.y;

                    float mainShadow = sampleSun ? SampleRetroPSXMainLightVolumeShadow(positionWS, _RetroSunParams.z) : 1.0;
                    float3 sunLight = sunColor * (phase * mainShadow * lightMask);
                    float3 locals = 0.0;
                    float3 fogLocals = 0.0;
                    if (_RetroLocalLightCount > 0)
                    {
                        LocalLights(positionWS, stepLength, volume, locals, fogLocals, visibilitySum, visibilityWeight);
                        locals *= lightMask;
                        fogLocals *= lightMask;
                    }

                    if (shaftDensity > 0.0)
                    {
                        float lit = mainShadow * lightMask;
                        float opacity = 1.0 - exp(-shaftDensity * lit * stepLength);
                        float shadowedBefore = (shadowedLength + (1.0 - lit) * 0.5 * stepLength) / (marchedLength + 0.5 * stepLength);
                        shaftIntegral += shaftThroughput * opacity * transmittance * shadowedBefore;
                        shaftThroughput *= 1.0 - opacity;
                        shadowedLength += (1.0 - lit) * stepLength;
                    }

                    float extinction = volume * _RetroVolumeParams1.x + fog;
                    if (extinction > 1e-6)
                    {
                        float3 volumeIncoming = _RetroVolumeAmbient.rgb * lerp(_RetroVolumeAmbient.a, 1.0, mainShadow) + locals;
                        if (!stylizedSun)
                            volumeIncoming += sunLight * _RetroVolumeParams1.w;
                        float3 fogEmission = _RetroFogVolumeColor.rgb + _RetroFogVolumeParams0.w * (sunLight + fogLocals);
                        float stepTransmittance = exp(-extinction * stepLength);
                        float integral = transmittance * (1.0 - stepTransmittance) / extinction;
                        scattering += integral * (volume * _RetroVolumeParams1.y * volumeIncoming + fog * fogEmission);
                        if (stylizedSun)
                        {
                            atmosphereIntegral += integral * volume;
                            sunIntegral += integral * volume * mainShadow * lightMask;
                        }
                        transmittance *= stepTransmittance;
                    }
                    if (transmittance < RETRO_MIN_TRANSMITTANCE) break;
                }

                float angularWeight = 2.0 * phase / (phase + rcp(RETRO_FOUR_PI));
                scattering += sunColor * (shaftIntegral * angularWeight);
                if (stylizedSun && atmosphereIntegral > 1e-5)
                {
                    float visibility = pow(saturate(sunIntegral / atmosphereIntegral), _RetroSunParams.y);
                    scattering += sunColor * (visibility * atmosphereIntegral * angularWeight * _RetroVolumeParams1.w * _RetroVolumeParams1.y);
                }

                float nearDistance = length(nearWS - rayOrigin);
                if (sceneDistance > nearDistance)
                {
                    [loop]
                    for (int index = 0; index < _RetroLocalLightCount; index++)
                    {
                        RetroVolumetricLightData light = _RetroVolumetricLights[index];
                        if (light.parameters.x < RETRO_LIGHT_SHAFT - 0.5) continue;
                        scattering += MarchShaft(index, light, rayOrigin, rayDirection, nearDistance, sceneDistance, steps, rayOffset, visibilitySum, visibilityWeight);
                    }
                }

                if (fogDensity > 0.0 && sceneDistance > rayLength && transmittance >= RETRO_MIN_TRANSMITTANCE)
                {
                    float3 tailStart = rayOrigin + rayDirection * rayLength;
                    float3 tailEnd = rayOrigin + rayDirection * sceneDistance;
                    float tail = exp(-FogOpticalDepth(tailStart, tailEnd) * (opaque ? 1.0 : _RetroFogVolumeParams1.z));
                    scattering += transmittance * (1.0 - tail) * _RetroFogVolumeColor.rgb;
                    transmittance *= tail;
                }

                if (_RetroLocalFogVolumeCount > 0)
                {
                    float localTransmittance = 1.0;
                    float3 localScattering = MarchLocalFogVolumes(rayOrigin, rayDirection, sceneDistance, phase, sunColor,
                        rayOffset, transmittance, scattering, localTransmittance);
                    scattering += localScattering;
                    transmittance *= localTransmittance;
                }

                if (_RetroPSXDebugMode == RETRO_DEBUG_LIGHT_VISIBILITY)
                {
                    float visibility = visibilityWeight > 1e-5 ? visibilitySum / visibilityWeight : 0.0;
                    return half4(visibility.xxx, 1.0);
                }
                return all(isfinite(scattering)) ? half4(max(scattering, 0.0), transmittance) : half4(0.0, 0.0, 0.0, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
