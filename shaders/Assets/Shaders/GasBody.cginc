// Far Future Weaponry: the gas giant's gas itself, for what draws it (GasCloud) and what's in it (KrakenGas: the gas in front).
#ifndef FFW_GASBODY
#define FFW_GASBODY
#include "Gas.cginc"
float4 _Axis, _Sun;
float _Burst, _Heat, _Thick, _Bright, _Life, _Flash, _Green;
float4 _First;      // (as it bursts: how far out it is all round at least; how much it's still one ball)

// The flash: the whole ball of it, white and thick at first, then thin.
float Shroud() { return _Flash * _Flash; }
float Ball(float r) { return smoothstep(_First.x + 0.02, _First.x - 0.03, r); }

// How much gas is here, and (hot) how much of it is orange.
float Gas(float3 p, out float hot)
{
    float r = length(p); float3 d = p / max(r, 1e-4);
    float gas = 0; hot = 0;
    if (_Burst > 0)
    {
        // streamers: some reach far further than others, each a ragged ray of gas
        float4 far_ = GasNoise(d + _Life * 0.02, 4.6), ray = GasNoise(d * (1 + 0.10 * r) + 3.1, 13);
        float reach = 0.34 + 1.7 * saturate(far_.r - 0.36) + 0.45 * (ray.g - 0.5); reach = max(reach, _First.x + 0.03 * _First.y);
        float body = smoothstep(reach, reach - lerp(0.30, 0.06, _First.y), r) * (0.16 + 3.2 * pow(ray.a, 2.5));
        body *= (0.35 + 0.65 * smoothstep(0, 0.25, r)) * smoothstep(1.0, lerp(0.70, 0.95, _First.y), r);
        // (blown outwards: a shell of it at first, thin within, so what's in there shows as soon as the flash has gone)
        body *= 1 - 0.94 * _First.y * smoothstep(_First.x, _First.x * 0.80, r);
        body += 12 * Shroud() * Ball(r);
        // rings: one round its equator, one across the beam
        float uneven = 0.10 * (far_.g - 0.5) + 0.05 * (ray.b - 0.5);
        float e1 = (p.y + 0.035 * (far_.r - 0.5)) / 0.022, w1 = (r - 0.86 - uneven) / 0.045, e2 = (dot(p, _Axis.xyz) + 0.05 * (far_.b - 0.5)) / 0.028, w2 = (r - 0.64 - 1.3 * uneven) / 0.045;
        float rough = 0.1 + 2.6 * pow(ray.r, 2) + 0.8 * ray.a, one = exp(-e1 * e1 - w1 * w1), two = exp(-e2 * e2 - w2 * w2);
        gas += _Burst * (body + (one * 4.5 + two * 4.0) * rough);
        hot = saturate(1.6 * far_.b - 0.45 + 0.5 * (1 - r) + two * 0.8 - one * 0.5);
    }
    if (_Burst < 1)
    {
        float3 q = p + float3(0, _Life * 0.01, 0);
        float3 w = GasNoise(q, 2.2).rgb - 0.5;
        float4 big = GasNoise(q + w * 0.55, 4), fine = GasNoise(q + w * 0.9, 11);
        float neb = 1.5 * pow(smoothstep(0.42, 0.88, big.r * 0.66 + fine.a * 0.30 + 0.06), 1.5) + 1.1 * pow(big.a, 4) + 0.05 * big.g;
        neb *= smoothstep(0.30, 0.55, big.g * 0.7 + w.b + 0.25);      // (dark lanes)
        neb *= smoothstep(1.0, 0.45, r + 0.35 * (big.b - 0.5));
        hot = lerp(0.55 * smoothstep(0.55, 0.80, big.b), hot, _Burst);
        gas += (1 - _Burst) * neb;
    }
    return gas;
}

// The gas along a ray (from inside or outside), as far as limit: its light, and (left) how much of what's behind shows.
float3 GasAlong(float3 eye, float3 ray, float limit, float2 pixel, out float left)
{
    left = 1;
    float mid = -dot(eye, ray); float3 q = eye + ray * mid, sum = 0;
    float in2 = 1 - dot(q, q);
    if (in2 <= 0) return sum;
    float half_ = sqrt(in2), from = max(0, mid - half_), to = min(mid + half_, limit);
    if (to <= from) return sum;
    const int Steps = 40;
    float ds = (to - from) / Steps;
    // (each pixel starts at its own point: no bands)
    float s = from + ds * frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
    for (int k = 0; k < Steps; k++)
    {
        float3 p = eye + ray * s; s += ds;
        float hot, gas = Gas(p, hot);
        if (gas < 0.004) continue;
        float some = 1 - exp(-gas * _Thick * ds * 3.2), r = length(p);
        // green, yellower where it's thick; orange where it's hot; lit by the core within and the sun outside
        float3 green = Toned(lerp(float3(0.07, 0.62, 0.26), float3(0.48, 1.0, 0.30), saturate(gas * 0.9)));
        float3 fire = lerp(float3(0.95, 0.30, 0.05), float3(1.0, 0.72, 0.30), saturate(gas * 0.6 * (0.4 + _Heat)));
        // (only the hottest of it stays orange for long)
        float3 c = lerp(green, fire, saturate(hot * (0.55 + 0.75 * _Heat)) * lerp(1, smoothstep(0.62, 0.92, hot), _Green));
        float light = 0.50 + 0.9 * _Heat * exp(-r * 1.5) + 0.35 * exp(-r * 5) + 0.22 * dot(p, _Sun.xyz);
        c = c * light + Toned(float3(0.80, 1, 0.78)) * _Flash * (0.5 * exp(-r * 2.5) + 0.85 * Ball(r));
        sum += left * some * c; left *= 1 - some;
        if (left < 0.02) break;
    }
    return sum;
}
#endif
