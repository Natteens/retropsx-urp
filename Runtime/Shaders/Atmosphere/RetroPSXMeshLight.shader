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
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "../Includes/RetroPSXNoise.hlsl"

            #define RETRO_VIEW_FADE_START 0.5
            #define RETRO_DITHER_AMPLITUDE 0.5
            #define RETRO_DUST_GAIN 2.0
            #define RETRO_SOURCE_SOFTNESS 0.05

            float4 _RetroMeshLightColor;
            float4 _RetroMeshLightFade;
            float4 _RetroMeshLightDust;
            float4 _RetroMeshLightFlicker;
            float4 _RetroMeshLightAxis;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float axial : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.axial = input.uv.x;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 toCamera = _WorldSpaceCameraPos - input.positionWS;
                float cameraDistance = length(toCamera);
                float3 view = toCamera / max(cameraDistance, 1e-4);
                float3 normal = SafeNormalize(input.normalWS);
                float fresnel = pow(saturate(abs(dot(normal, view))), _RetroMeshLightFade.x);

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float fragmentDepth = -TransformWorldToView(input.positionWS).z;
                float depthGap = sceneDepth - fragmentDepth;
                float depthFade = _RetroMeshLightFade.y > 0.0 ? saturate(depthGap / _RetroMeshLightFade.y) : step(0.0, depthGap);
                float cameraFade = _RetroMeshLightFade.z > 0.0 ? smoothstep(0.0, _RetroMeshLightFade.z, cameraDistance) : 1.0;
                float alignment = abs(dot(view, _RetroMeshLightAxis.xyz));
                float viewFade = 1.0 - _RetroMeshLightFade.w * smoothstep(RETRO_VIEW_FADE_START, 1.0, alignment);

                float axial = saturate(input.axial);
                float axialFade = pow(1.0 - axial, _RetroMeshLightDust.w) * smoothstep(0.0, RETRO_SOURCE_SOFTNESS, axial + RETRO_SOURCE_SOFTNESS * 0.5);

                float time = _Time.y;
                float seed = _RetroMeshLightAxis.w;
                float dustNoise = RetroPSX_Fbm3(input.positionWS * _RetroMeshLightDust.y + _RetroMeshLightAxis.xyz * (time * _RetroMeshLightDust.z) + seed);
                float dust = lerp(1.0, dustNoise * RETRO_DUST_GAIN, _RetroMeshLightDust.x);
                float flicker = 1.0 - _RetroMeshLightFlicker.x * RetroPSX_ValueNoise3(float3(time * _RetroMeshLightFlicker.y, seed, seed));
                if (_RetroMeshLightFlicker.z > 0.0)
                    flicker *= step(frac(time * _RetroMeshLightFlicker.z + seed), _RetroMeshLightFlicker.w);

                float dither = 1.0 + (RetroPSX_PSXRayOffset(int2(input.positionCS.xy)) - 0.5) * _RetroMeshLightColor.a * RETRO_DITHER_AMPLITUDE;
                float intensity = fresnel * depthFade * cameraFade * viewFade * axialFade * dust * flicker * dither;
                return half4(_RetroMeshLightColor.rgb * max(intensity, 0.0), 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
