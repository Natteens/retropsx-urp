Shader "Hidden/RetroPSX/CRT"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "CRT Display"

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _RetroCRTParams0;
            float4 _RetroCRTParams1;
            float4 _RetroCRTParams2;
            float4 _RetroCRTGrid;
            float _RetroPixelBloom;

            #define RETRO_SCANLINE_SHAPE 2.0
            #define RETRO_SCANLINE_MEAN_DARKENING (1.0 / 3.0)
            #define RETRO_SCANLINE_MIN_PIXELS 1.0
            #define RETRO_SCANLINE_FULL_PIXELS 2.0
            #define RETRO_MASK_PHASES 3.0
            #define RETRO_MASK_DIM 0.6
            #define RETRO_MASK_MEAN_DARKENING ((1.0 - RETRO_MASK_DIM) * 2.0 / 3.0)

            float2 RasterLine(float2 uv)
            {
                return uv * _RetroCRTGrid.xy + _RetroCRTGrid.zw;
            }

            half ScanlineWeight(float row, float strength)
            {
                float pixelsPerRow = 1.0 / max(fwidth(row), 1e-5);
                float visible = saturate((pixelsPerRow - RETRO_SCANLINE_MIN_PIXELS) / (RETRO_SCANLINE_FULL_PIXELS - RETRO_SCANLINE_MIN_PIXELS));
                float effective = strength * visible;
                float edge = abs(frac(row) - 0.5) * 2.0;
                float scan = 1.0 - effective * pow(edge, RETRO_SCANLINE_SHAPE);
                return scan / (1.0 - effective * RETRO_SCANLINE_MEAN_DARKENING);
            }

            half3 MaskWeight(float2 pixel, int maskMode, float strength)
            {
                float phase = fmod(floor(pixel.x), RETRO_MASK_PHASES);
                half3 mask = phase < 1.0
                    ? half3(1.0, RETRO_MASK_DIM, RETRO_MASK_DIM)
                    : phase < 2.0
                        ? half3(RETRO_MASK_DIM, 1.0, RETRO_MASK_DIM)
                        : half3(RETRO_MASK_DIM, RETRO_MASK_DIM, 1.0);
                if (maskMode == 1 && fmod(floor(pixel.y), 2.0) > 0.5)
                    mask = mask.bgr;
                return lerp(half3(1.0, 1.0, 1.0), mask, strength) / (1.0 - strength * RETRO_MASK_MEAN_DARKENING);
            }
            float _RetroPreserveAlpha;

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            half4 SamplePremultiplied(float2 uv)
            {
                float2 texel = _BlitTexture_TexelSize.xy;
                float2 pixel = uv * _BlitTexture_TexelSize.zw - 0.5;
                float2 basePixel = floor(pixel);
                float2 blend = frac(pixel);

                half4 sample00 = SAMPLE_TEXTURE2D(
                    _BlitTexture, sampler_PointClamp, (basePixel + float2(0.5, 0.5)) * texel);
                half4 sample10 = SAMPLE_TEXTURE2D(
                    _BlitTexture, sampler_PointClamp, (basePixel + float2(1.5, 0.5)) * texel);
                half4 sample01 = SAMPLE_TEXTURE2D(
                    _BlitTexture, sampler_PointClamp, (basePixel + float2(0.5, 1.5)) * texel);
                half4 sample11 = SAMPLE_TEXTURE2D(
                    _BlitTexture, sampler_PointClamp, (basePixel + float2(1.5, 1.5)) * texel);

                float4 weights = float4(
                    (1.0 - blend.x) * (1.0 - blend.y),
                    blend.x * (1.0 - blend.y),
                    (1.0 - blend.x) * blend.y,
                    blend.x * blend.y);

                half alpha =
                    sample00.a * weights.x +
                    sample10.a * weights.y +
                    sample01.a * weights.z +
                    sample11.a * weights.w;
                half3 premultiplied =
                    sample00.rgb * sample00.a * weights.x +
                    sample10.rgb * sample10.a * weights.y +
                    sample01.rgb * sample01.a * weights.z +
                    sample11.rgb * sample11.a * weights.w;

                half3 color = alpha > 0.0001 ? premultiplied / alpha : half3(0.0, 0.0, 0.0);
                return half4(color, alpha);
            }

            half4 SampleDisplay(float2 uv)
            {
                // A single exit: the DX12 compiler reports an early return here as a possibly uninitialized result.
                half4 result;
                if (_RetroPreserveAlpha <= 0.5)
                    result = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, uv);
                else
                    result = SamplePremultiplied(uv);
                return result;
            }

            half3 SampleCoveredColor(float2 uv, half4 centerSample)
            {
                half4 sample = SampleDisplay(uv);
                if (_RetroPreserveAlpha <= 0.5)
                    return sample.rgb;

                half coverage = saturate(sample.a / max(centerSample.a, 0.0001));
                return lerp(centerSample.rgb, sample.rgb, coverage);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float2 centered = uv * 2.0 - 1.0;
                float radius2 = dot(centered, centered);

                centered *= 1.0 + radius2 * _RetroCRTParams0.w;
                uv = centered * 0.5 + 0.5;
                uv = (uv - 0.5) * (1.0 + _RetroCRTParams1.x) + 0.5;

                float2 rasterLine = RasterLine(uv);
                half scanWeight = ScanlineWeight(rasterLine.y, saturate(_RetroCRTParams0.x));
                int maskMode = (int)_RetroCRTParams0.z;
                half3 maskWeight = maskMode > 0 ? MaskWeight(input.positionCS.xy, maskMode, saturate(_RetroCRTParams0.y)) : half3(1.0, 1.0, 1.0);

                if (any(uv < 0.0) || any(uv > 1.0))
                    return half4(0.0, 0.0, 0.0, _RetroPreserveAlpha > 0.5 ? 0.0 : 1.0);

                float2 texel = _BlitTexture_TexelSize.xy;
                float chroma = _RetroCRTParams2.x * texel.x;

                half4 centerSample = SampleDisplay(uv);
                if (_RetroPreserveAlpha > 0.5 && centerSample.a <= 0.0001)
                    return half4(0.0, 0.0, 0.0, 0.0);

                half red = SampleCoveredColor(uv + float2(chroma, 0), centerSample).r;
                half green = centerSample.g;
                half blue = SampleCoveredColor(uv - float2(chroma, 0), centerSample).b;
                half3 color = half3(red, green, blue);

                half3 neighbors =
                    SampleCoveredColor(uv + float2(texel.x, 0), centerSample) +
                    SampleCoveredColor(uv - float2(texel.x, 0), centerSample);

                color = lerp(color, (color * 2.0 + neighbors) * 0.25, saturate(_RetroCRTParams1.z));

                half luma = dot(color, half3(0.299, 0.587, 0.114));
                color = lerp(color, lerp(color, luma.xxx, 0.25), saturate(_RetroCRTParams1.w));

                color *= scanWeight * maskWeight;

                float vignette = saturate(1.0 - radius2 * _RetroCRTParams1.y);
                color *= vignette;

                color += (Hash12(input.positionCS.xy + _Time.y) - 0.5) * _RetroCRTParams2.y;

                if (_RetroCRTParams2.w > 0.5)
                    color *= lerp(0.78, 1.0, step(0.5, frac((floor(rasterLine.y) + floor(_Time.y * 60.0)) * 0.5)));

                color += max(color - 0.7, 0.0) * _RetroPixelBloom;
                color *= _RetroCRTParams2.z;

                return half4(max(color, 0.0), _RetroPreserveAlpha > 0.5 ? centerSample.a : 1.0);
            }

            ENDHLSL
        }
    }

    Fallback Off
}
