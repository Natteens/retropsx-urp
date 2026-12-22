#ifndef RETROPSX_NOISE_INCLUDED
#define RETROPSX_NOISE_INCLUDED

#define RETROPSX_NOISE_OCTAVES 3
#define RETROPSX_PSX_MATRIX_SIZE 4
#define RETROPSX_PSX_MATRIX_OFFSET 4.5
#define RETROPSX_PSX_MATRIX_RANGE 8.0

static const float RetroPSX_PSXOffsetTable[16] =
{
    -4.0, 0.0, -3.0, 1.0,
     2.0, -2.0, 3.0, -1.0,
    -3.0, 1.0, -4.0, 0.0,
     3.0, -1.0, 2.0, -2.0
};

static const float RetroPSX_Bayer4Threshold[16] =
{
    0.03125, 0.53125, 0.15625, 0.65625,
    0.78125, 0.28125, 0.90625, 0.40625,
    0.21875, 0.71875, 0.09375, 0.59375,
    0.96875, 0.46875, 0.84375, 0.34375
};

float RetroPSX_Bayer4(int2 pixel)
{
    return RetroPSX_Bayer4Threshold[(pixel.y & 3) * 4 + (pixel.x & 3)];
}

float RetroPSX_Hash12(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float RetroPSX_Hash13(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float RetroPSX_ValueNoise3(float3 p)
{
    float3 cell = floor(p);
    float3 local = frac(p);
    float3 weight = local * local * (3.0 - 2.0 * local);
    float n000 = RetroPSX_Hash13(cell);
    float n100 = RetroPSX_Hash13(cell + float3(1.0, 0.0, 0.0));
    float n010 = RetroPSX_Hash13(cell + float3(0.0, 1.0, 0.0));
    float n110 = RetroPSX_Hash13(cell + float3(1.0, 1.0, 0.0));
    float n001 = RetroPSX_Hash13(cell + float3(0.0, 0.0, 1.0));
    float n101 = RetroPSX_Hash13(cell + float3(1.0, 0.0, 1.0));
    float n011 = RetroPSX_Hash13(cell + float3(0.0, 1.0, 1.0));
    float n111 = RetroPSX_Hash13(cell + float3(1.0, 1.0, 1.0));
    float x00 = lerp(n000, n100, weight.x);
    float x10 = lerp(n010, n110, weight.x);
    float x01 = lerp(n001, n101, weight.x);
    float x11 = lerp(n011, n111, weight.x);
    return lerp(lerp(x00, x10, weight.y), lerp(x01, x11, weight.y), weight.z);
}

float RetroPSX_Fbm3(float3 p)
{
    float sum = 0.0;
    float amplitude = 0.5;
    float total = 0.0;
    [unroll]
    for (int octave = 0; octave < RETROPSX_NOISE_OCTAVES; octave++)
    {
        sum += RetroPSX_ValueNoise3(p) * amplitude;
        total += amplitude;
        p = p * 2.03 + 17.0;
        amplitude *= 0.5;
    }
    return sum / total;
}

float RetroPSX_InterleavedGradient(float2 pixel)
{
    return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
}

float RetroPSX_PSXRayOffset(int2 pixel)
{
    int2 cell = pixel & (RETROPSX_PSX_MATRIX_SIZE - 1);
    return (RetroPSX_PSXOffsetTable[cell.y * RETROPSX_PSX_MATRIX_SIZE + cell.x] + RETROPSX_PSX_MATRIX_OFFSET) / RETROPSX_PSX_MATRIX_RANGE;
}

#endif
