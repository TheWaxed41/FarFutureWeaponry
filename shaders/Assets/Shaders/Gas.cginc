// Far Future Weaponry: what the gas giant's shaders share. Everything's in the frame of the object drawn (body radii).
#ifndef FFW_GAS
#define FFW_GAS
sampler3D _Noise;       // (r, g, b: soft noise, unlike each other; a: ridges)
float4 _Ball[8];        // other bodies that may be in front: where (xyz), how big (w)
float _Balls;
float _Pixel;           // (a pixel's size at the body)

float4 GasNoise(float3 p, float often) { return tex3Dlod(_Noise, float4(p * often * 0.25, max(0, log2(_Pixel * often * 16 + 1e-6)))); }

// How far along the ray the first of the other bodies is.
float GasBlocked(float3 eye, float3 ray)
{
    float first = 1e9;
    for (int k = 0; k < 8; k++)
    {
        if (k >= _Balls) break;
        float3 to = _Ball[k].xyz - eye;
        float along = dot(to, ray); float3 off = to - ray * along;
        float in2 = _Ball[k].w * _Ball[k].w - dot(off, off);
        if (along > 0 && in2 > 0) first = min(first, max(0, along - sqrt(in2)));
    }
    return first;
}

float4 _Tone;           // the gas's own colour, if it isn't Jool's green (w: 1)
// One of Jool's greens in this one's colour: as bright, and as pale.
float3 Toned(float3 green)
{
    float most = max(green.r, max(green.g, green.b)), least = min(green.r, min(green.g, green.b));
    return _Tone.w > 0.5 ? most * lerp(1, _Tone.rgb, (most - least) / max(most, 1e-4)) : green;
}

float3 GasHot(float h) { return float3(1.0, 0.36, 0.06) * h + float3(1.0, 0.75, 0.35) * pow(saturate(h), 3) * 0.8; }
#endif
