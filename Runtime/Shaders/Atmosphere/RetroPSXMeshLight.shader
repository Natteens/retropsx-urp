Shader "Hidden/RetroPSX/MeshLight"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Mesh Light"
            Blend One One, Zero One
            ZWrite Off
            ZTest Always
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "../Includes/RetroPSXNoise.hlsl"

            #define RETRO_BEAM_STEPS 24
            #define RETRO_VIEW_FADE_START 0.5
            #define RETRO_DUST_GAIN 2.0
            #define RETRO_SOURCE_SOFTNESS 0.05
            #define RETRO_EPSILON 1e-5
            #define RETRO_BEAM_GRADIENT_SAMPLES 32.0

            TEXTURE2D(_RetroBeamGradients);
            float4 _RetroMeshLightStyle;
            float4 _RetroMeshLightGradient;
            float4 _RetroMeshLightColor;
            float4 _RetroMeshLightFade;
            float4 _RetroMeshLightDust;
            float4 _RetroMeshLightFlicker;
            float4 _RetroMeshLightAxis;
            float4 _RetroMeshLightPosition;
            float4 _RetroMeshLightCone;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float4 BeamGradient(float t)
            {
                float u = (0.5 + saturate(t) * (RETRO_BEAM_GRADIENT_SAMPLES - 1.0)) / RETRO_BEAM_GRADIENT_SAMPLES;
                return SAMPLE_TEXTURE2D_LOD(_RetroBeamGradients, sampler_LinearClamp, float2(u, _RetroMeshLightGradient.x), 0.0);
            }

            float PolygonRadial(float3 perpendicular, float3 right, float3 up, float sides)
            {
                float sector = TWO_PI / sides;
                float angle = atan2(dot(perpendicular, up), dot(perpendicular, right));
                float offset = angle - sector * (floor(angle / sector) + 0.5);
                return length(perpendicular) * cos(offset);
            }

            bool ClipCone(float3 origin, float3 ray, float3 apex, float3 axis, float cosineSquared, float lower, float upper,
                inout float entry, inout float exit)
            {
                float3 offset = origin - apex;
                float slope = dot(ray, axis);
                float height = dot(offset, axis);
                if (abs(slope) > RETRO_EPSILON)
                {
                    float first = (lower - height) / slope;
                    float second = (upper - height) / slope;
                    entry = max(entry, min(first, second));
                    exit = min(exit, max(first, second));
                }
                else if (height < lower || height > upper)
                    return false;

                float a = slope * slope - cosineSquared;
                float b = slope * height - cosineSquared * dot(ray, offset);
                float c = height * height - cosineSquared * dot(offset, offset);
                if (abs(a) < RETRO_EPSILON)
                {
                    if (abs(b) < RETRO_EPSILON)
                        return c >= 0.0 && exit > entry;
                    float root = -c / (2.0 * b);
                    if (b > 0.0) entry = max(entry, root);
                    else exit = min(exit, root);
                    return exit > entry;
                }

                float discriminant = b * b - a * c;
                if (discriminant < 0.0)
                    return false;
                float spread = sqrt(discriminant);
                float closer = min((-b - spread) / a, (-b + spread) / a);
                float farther = max((-b - spread) / a, (-b + spread) / a);
                if (a < 0.0)
                {
                    entry = max(entry, closer);
                    exit = min(exit, farther);
                }
                else if (slope > 0.0)
                    entry = max(entry, farther);
                else
                    exit = min(exit, closer);
                return exit > entry;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                bool ortho = unity_OrthoParams.w > 0.5;
                float3 viewForward = -UNITY_MATRIX_V[2].xyz;
                float3 rayOrigin = _WorldSpaceCameraPos;
                float3 ray = SafeNormalize(input.positionWS - rayOrigin);
                if (ortho)
                {
                    ray = viewForward;
                    rayOrigin = input.positionWS - ray * dot(input.positionWS - _WorldSpaceCameraPos, ray);
                }

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEye = ortho ? LinearDepthToEyeDepth(rawDepth) : LinearEyeDepth(rawDepth, _ZBufferParams);
                float sceneDistance = sceneEye / max(dot(ray, viewForward), RETRO_EPSILON);

                float range = max(_RetroMeshLightPosition.w, RETRO_EPSILON);
                float3 axis = _RetroMeshLightAxis.xyz;
                float tangent = max(_RetroMeshLightCone.x, RETRO_EPSILON);
                float apexOffset = _RetroMeshLightCone.y / tangent;
                float3 apex = _RetroMeshLightPosition.xyz - axis * apexOffset;
                float sides = max(_RetroMeshLightStyle.w, 3.0);
                float3 right = _RetroMeshLightStyle.xyz;
                float3 up = cross(axis, right);
                float circumscribed = tangent / cos(PI / sides);
                float cosineSquared = rcp(1.0 + circumscribed * circumscribed);
                float entry = 0.0;
                float exit = sceneDistance;
                if (!ClipCone(rayOrigin, ray, apex, axis, cosineSquared, apexOffset, apexOffset + range, entry, exit))
                    return 0.0;

                float time = _Time.y;
                float seed = _RetroMeshLightAxis.w;
                float softness = _RetroMeshLightCone.z;
                float stepLength = (exit - entry) / RETRO_BEAM_STEPS;
                float opticalDepth = 0.0;
                float3 colorDepth = 0.0;
                [loop]
                for (int stepIndex = 0; stepIndex < RETRO_BEAM_STEPS; stepIndex++)
                {
                    float distanceAlongRay = entry + (stepIndex + 0.5) * stepLength;
                    float3 positionWS = rayOrigin + ray * distanceAlongRay;
                    float3 relative = positionWS - apex;
                    float height = dot(relative, axis);
                    float radial = saturate(PolygonRadial(relative - height * axis, right, up, sides) / max(height * tangent, RETRO_EPSILON));
                    float axial01 = saturate((height - apexOffset) / range);
                    float edge = 1.0 - smoothstep(1.0 - softness, 1.0, radial);
                    float core = pow(saturate(1.0 - radial * radial), _RetroMeshLightFade.x);
                    float axialFade = pow(1.0 - axial01, _RetroMeshLightDust.w) * smoothstep(0.0, RETRO_SOURCE_SOFTNESS, axial01);
                    float surfaceFade = _RetroMeshLightFade.y > 0.0 ? saturate((sceneDistance - distanceAlongRay) / _RetroMeshLightFade.y) : 1.0;
                    float cameraFade = _RetroMeshLightFade.z > 0.0 ? smoothstep(0.0, _RetroMeshLightFade.z, distanceAlongRay) : 1.0;
                    float dustNoise = RetroPSX_Fbm3(positionWS * _RetroMeshLightDust.y + axis * (time * _RetroMeshLightDust.z) + seed);
                    float dust = lerp(1.0, dustNoise * RETRO_DUST_GAIN, _RetroMeshLightDust.x);
                    float fog = exp(-_RetroMeshLightCone.w * distanceAlongRay);
                    float4 tint = BeamGradient(axial01);
                    float weight = edge * core * axialFade * surfaceFade * cameraFade * dust * fog * stepLength;
                    opticalDepth += weight;
                    colorDepth += tint.rgb * (tint.a * weight);
                }
                float3 beamColor = colorDepth / max(opticalDepth, RETRO_EPSILON);

                float alignment = abs(dot(ray, axis));
                float viewFade = 1.0 - _RetroMeshLightFade.w * smoothstep(RETRO_VIEW_FADE_START, 1.0, alignment);
                float flicker = 1.0 - _RetroMeshLightFlicker.x * RetroPSX_ValueNoise3(float3(time * _RetroMeshLightFlicker.y, seed, seed));
                if (_RetroMeshLightFlicker.z > 0.0)
                    flicker *= step(frac(time * _RetroMeshLightFlicker.z + seed), _RetroMeshLightFlicker.w);

                float scattering = _RetroMeshLightColor.a * (1.0 - exp(-opticalDepth)) * viewFade * flicker;
                return half4(_RetroMeshLightColor.rgb * beamColor * max(scattering, 0.0), 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
