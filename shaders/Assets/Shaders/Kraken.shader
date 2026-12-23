Shader "FarFutureWeaponry/Kraken"
{
    // Far Future Weaponry: the Kraken of Jool, drawn by itself into its own picture (light, and how much of what's behind it
    // shows through), which KrakenGas.shader puts into the scene. Clear green flesh, lit at its edges, full of glowing threads
    // and sparks (models/Kraken/build.py's materials, the ones the user approved). Its limbs follow points worked out by
    // KrakenSwim.cs and handed over in a small texture. Everything's in its own frame: lengths in Krakens, ahead is +Z.
    Properties
    {
        _Nodes ("Its limbs' points", 2D) = "black" {}
        _Noise ("Noise", 3D) = "" {}
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "Gas.cginc"
    sampler2D _Nodes;
    float4 _NodesSize;      // (points of a limb, rows)
    float4x4 _ToClip;       // (its frame to the picture)
    float4 _Body;           // (breath, bend x, bend y, its fins' beat)
    float4 _Pulse;          // (its heart's swelling, how far down its vessels the light is, time)
    float4 _From;           // (where it's seen from)
    float4 _SunDir;
    float4 _LookL, _LookR;  // (where its eyes look, each in its own frame)
    float _Light, _There, _Eyes;
    float4 _Stretch;        // (as it jumps: drawn out this much longer, and this much thinner; its light: this much more)

    struct app { float4 vertex : POSITION; float3 normal : NORMAL; float4 how : TEXCOORD0; float4 rest : TEXCOORD1; float2 mat : TEXCOORD2; };
    struct v2f { float4 pos : SV_POSITION; float3 at : TEXCOORD0; float3 n : TEXCOORD1; float4 rest : TEXCOORD2; float3 mat : TEXCOORD3; };

    float3 Node(float limb, float k, float side) { return tex2Dlod(_Nodes, float4((k + 0.5) / _NodesSize.x, (limb * 2 + side + 0.5) / _NodesSize.y, 0, 0)).xyz; }
    // A limb's place, direction and side, q (0-1) of the way down: a smooth curve through its points.
    void Curve(float limb, float q, out float3 p, out float3 d, out float3 a)
    {
        float last = _NodesSize.x - 1, x = saturate(q) * last, i = min(floor(x), last - 1), t = x - i;
        float3 p0 = Node(limb, max(i - 1, 0), 0), p1 = Node(limb, i, 0), p2 = Node(limb, i + 1, 0), p3 = Node(limb, min(i + 2, last), 0);
        float3 m1 = i > 0.5 ? (p2 - p0) * 0.5 : p2 - p1, m2 = i < last - 1.5 ? (p3 - p1) * 0.5 : p2 - p1;
        float t2 = t * t, t3 = t2 * t;
        p = p1 * (2 * t3 - 3 * t2 + 1) + m1 * (t3 - 2 * t2 + t) + p2 * (3 * t2 - 2 * t3) + m2 * (t3 - t2);
        d = p1 * (6 * t2 - 6 * t) + m1 * (3 * t2 - 4 * t + 1) + p2 * (6 * t - 6 * t2) + m2 * (3 * t2 - 2 * t);
        d /= max(length(d), 1e-9);
        a = lerp(Node(limb, i, 1), Node(limb, i + 1, 1), t); a -= d * dot(a, d); a /= max(length(a), 1e-9);
    }
    float Soft(float x) { x = saturate(x); return x * x * (3 - 2 * x); }
    // The body as it breathes and turns.
    float3 Warp(float3 v)
    {
        float on = Soft((v.z - 0.055) / 0.10) * Soft((0.48 - v.z) / 0.16), k = 1 + _Body.x * on, far_ = max(v.z - 0.055, 0); far_ *= far_;
        return float3(v.x * k + _Body.y * far_, v.y * k + _Body.z * far_, v.z);
    }
    float Flap(float q, float U, float s)       // (how far a fin is up, there)
    {
        float b = _Body.w;
        return (0.030 * q + 0.030 * q * q) * sin(U * 13 - q * 3.2 + s * 0.7 + b) + 0.022 * q * q * sin(U * 29 + q * 5 + 1.7 * b) + 0.030 * pow(max(q, 0), 1.5) * sin(b);
    }
    v2f vert(app v)
    {
        v2f o; float3 p = v.vertex.xyz, n = v.normal; float kind = v.how.x;
        if (kind > 0.5 && kind < 1.5)           // a limb: so far down it, and so far out
        {
            float3 c, d, a; Curve(v.how.y, v.how.z, c, d, a); float3 b = cross(d, a);
            p = c + a * v.vertex.x + b * v.vertex.y + d * v.vertex.z; n = a * v.normal.x + b * v.normal.y + d * v.normal.z;
        }
        else if (kind > 1.5 && kind < 2.5)      // a fin
        {
            float s = v.how.y, q = v.how.z, U = v.how.w, y = Flap(q, U, s);
            p = Warp(float3(s * (v.vertex.x + v.vertex.y * (1 - 0.10 * sin(_Body.w))), y, v.vertex.z));
            n = normalize(float3(-s * (Flap(q + 0.01, U, s) - y) / 0.0016, 1, -(Flap(q, U + 0.01, s) - y) / 0.0023));
        }
        else if (kind > 2.5 && kind < 3.5)      // the web between two arms
        {
            float3 c0, d0, a0, c1, d1, a1; Curve(v.how.y, v.how.z, c0, d0, a0); Curve(v.how.w, v.how.z, c1, d1, a1);
            float w = v.vertex.x; p = lerp(c0, c1, w); float3 out_ = float3(p.xy, 0) / max(length(p.xy), 1e-6);
            p += out_ * 0.010 * sin(3.14159 * w) * sin(v.vertex.y * 2.8274);
            n = cross(c1 - c0, d0 + d1); n /= max(length(n), 1e-9);
        }
        else
        {
            if (kind > 3.5 && kind < 4.5) p = (p - float3(0, 0, 0.155)) * (1 + _Pulse.x) + float3(0, 0, 0.155);
            p = Warp(p);
        }
        p = float3(p.xy * _Stretch.y, (p.z + 0.5) * _Stretch.x - 0.5);
        o.pos = mul(_ToClip, float4(p, 1)); o.at = p; o.n = n; o.rest = v.rest; o.mat = float3(v.mat, v.how.y);
        return o;
    }

    // ---- Noise ----

    uint3 Mix(uint3 v)
    {
        v = v * 1664525u + 1013904223u; v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y; v ^= v >> 16u; v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y; return v;
    }
    float3 Rand(float3 cell) { return float3(Mix(uint3(int3(cell) + 4096))) * (1.0 / 4294967295.0); }
    float Slope(float3 cell, float3 f) { return dot(Rand(cell) * 2 - 1, f); }
    float Waves(float3 x)       // (about -1 to 1)
    {
        float3 i = floor(x), f = x - i, u = f * f * f * (f * (f * 6 - 15) + 10);
        return 1.35 * lerp(lerp(lerp(Slope(i, f), Slope(i + float3(1, 0, 0), f - float3(1, 0, 0)), u.x), lerp(Slope(i + float3(0, 1, 0), f - float3(0, 1, 0)), Slope(i + float3(1, 1, 0), f - float3(1, 1, 0)), u.x), u.y),
                           lerp(lerp(Slope(i + float3(0, 0, 1), f - float3(0, 0, 1)), Slope(i + float3(1, 0, 1), f - float3(1, 0, 1)), u.x), lerp(Slope(i + float3(0, 1, 1), f - float3(0, 1, 1)), Slope(i + float3(1, 1, 1), f - float3(1, 1, 1)), u.x), u.y), u.z);
    }
    // Fine bright threads: where the noise crosses nothing. Finer than a pixel (fine: a pixel, here) they fade to their mean.
    float Web(float3 p, float often, float width, float fine)
    {
        float clear_ = 1 - smoothstep(0.25, 0.9, fine * often);
        float mean = width * 0.55;
        if (clear_ <= 0) return mean;
        float n = 0.36 * Waves(p * often) + 0.16 * Waves(p * often * 2 + 7.3);
        float w = max(width, fine * often * 0.35), l = saturate(1 - abs(n) / w);
        return lerp(mean, l * l * (width / w), clear_);
    }
    float3 Green(float v)       // (from deep emerald to mint)
    {
        const float3 a = float3(0, 0.010, 0.004), b = float3(0.001, 0.075, 0.026), c = float3(0.008, 0.34, 0.115), d = float3(0.10, 0.88, 0.38), e = float3(0.80, 1.0, 0.86);
        return v < 0.20 ? lerp(a, b, saturate(v / 0.20)) : v < 0.45 ? lerp(b, c, (v - 0.20) / 0.25) : v < 0.72 ? lerp(c, d, (v - 0.45) / 0.27) : lerp(d, e, saturate((v - 0.72) / 0.28));
    }

    // Hidden behind the core or a moon?
    void Clear(float3 at)
    {
        float3 ray = at - _From.xyz; float far_ = length(ray);
        clip(GasBlocked(_From.xyz, ray / max(far_, 1e-9)) - far_ * 0.9999);
    }

    float4 Flesh(v2f i, float side)
    {
        float3 to = _From.xyz - i.at; to /= max(length(to), 1e-9); float3 n = i.n / max(length(i.n), 1e-9);
        float up = dot(n, to); clip(up * side);
        Clear(i.at);
        int kind = (int)(i.mat.y + 0.5); float edge = i.mat.x, u = i.rest.w;
        // (body, arms, tentacles, tendrils, fins, web, suckers, lids: glow, rim, threads, sparks / rim's sharpness, clearness, light held, wet)
        const float4 A[8] = { float4(0.02, 0.78, 0.68, 1.4), float4(0.02, 0.72, 0.60, 1.2), float4(0.06, 0.55, 0.40, 0.6), float4(0.20, 0.30, 0.20, 0.25), float4(0.07, 0.40, 1.25, 1.0), float4(0.04, 0.40, 0.55, 0.7), float4(0, 0.35, 0, 0), float4(0.05, 0.55, 0.30, 0.3) };
        const float4 B[8] = { float4(3.4, 0.62, 0.26, 0.11), float4(3.2, 0.58, 0.24, 0.11), float4(2.4, 0.66, 0.20, 0.16), float4(1.5, 0.95, 0.10, 0.05), float4(2.0, 0.84, 0.16, 0), float4(2.5, 0.86, 0.12, 0), float4(2.4, 0.85, 0.05, 0.16), float4(2.2, 0.25, 0.12, 0.16) };
        float4 a = A[kind], b = B[kind]; float3 rest = i.rest.xyz; float fine = length(fwidth(rest)) * 0.7;
        float face = pow(max(1 - abs(up), 0), b.x), glow = a.x + face * a.y, threads = 0;
        float4 soft = tex3Dlod(_Noise, float4(rest * 6.5, 0));
        if (a.z > 0)
        {
            float3 q = rest + (soft.rgb - 0.5) * 0.042;
            threads = (Web(q, 34, 0.030, fine) * 0.9 + Web(q, 85, 0.035, fine) * 0.55 + Web(q, 210, 0.05, fine) * 0.28) * (0.30 + 0.9 * smoothstep(0.36, 0.66, soft.r));
            glow += threads * a.z;
        }
        if (kind == 6) glow = u * 0.42 + face * 0.35;
        float lump = tex3Dlod(_Noise, float4(rest * 2.75 + 0.37, 0)).g;
        glow += b.z * pow(smoothstep(0.30, 0.74, lump), 1.6);
        if (kind != 0 && kind != 4 && kind != 5) glow += u * u * 0.132;
        if (side < 0) glow *= 0.45;
        glow *= edge;
        float3 c = Green(glow) * (0.30 + 1.15 * glow);
        // sparks
        if (a.w > 0)
        {
            float3 s = rest * 150, cell = floor(s), r = Rand(cell); float seen = saturate(1.2 - fine * 150 * 1.1);
            if (r.x > 0.86 && seen > 0) { float3 o = s - cell - (0.25 + 0.5 * Rand(cell + 57)); c += float3(0.80, 1.0, 0.55) * 3.2 * a.w * edge * seen * (1 - smoothstep(0.03, 0.19, length(o))) * (0.65 + 0.35 * sin(_Pulse.z * 2.5 + r.y * 40)); }
        }
        // wet: the Sun's highlight
        n += (soft.gbr - 0.5) * 0.9 + threads * 0.25; n /= max(length(n), 1e-9);
        float3 half_ = to + _SunDir.xyz; half_ /= max(length(half_), 1e-9);
        if (side > 0) c += float3(0.55, 1, 0.70) * b.w * edge * 2.0 * pow(saturate(dot(n, half_)), 90) * saturate(dot(n, _SunDir.xyz) * 4);
        float through = lerp(1, b.y * 0.94 * lerp(0.62, 1, _Light), edge * _There);
        return float4(c * _There * lerp(0.03, 1, _Light) * (1 + _Stretch.z), through);
    }
    float4 back(v2f i) : SV_Target { return Flesh(i, -1); }
    float4 front(v2f i) : SV_Target { return Flesh(i, 1); }

    float4 inner(v2f i) : SV_Target     // its heart (0) and vessels (1), lit by each stroke
    {
        Clear(i.at);
        float3 to = _From.xyz - i.at; to /= max(length(to), 1e-9); float f = abs(dot(i.n / max(length(i.n), 1e-9), to)); float3 c; float add_;
        float w = (i.rest.w - _Pulse.y) / 0.16, wave = 1 + 2.6 * exp(-w * w);
        if (i.mat.y < 0.5) { c = f < 0.35 ? lerp(float3(0, 0.10, 0.04), float3(0.03, 0.42, 0.16), f / 0.35) : f < 0.72 ? lerp(float3(0.03, 0.42, 0.16), float3(0.22, 0.90, 0.42), (f - 0.35) / 0.37) : lerp(float3(0.22, 0.90, 0.42), float3(0.85, 1, 0.72), (f - 0.72) / 0.28); add_ = 0.25; }
        else { c = 0.75 * (f < 0.6 ? lerp(float3(0, 0.10, 0.04), float3(0.04, 0.55, 0.22), f / 0.6) : lerp(float3(0.04, 0.55, 0.22), float3(0.40, 1, 0.55), (f - 0.6) / 0.4)); add_ = 0.8; }
        return float4(c * wave * _There * lerp(0.10, 1, _Light) * (1 + _Stretch.z) * i.mat.x, lerp(1, add_, _There));
    }

    float4 eyes(v2f i) : SV_Target
    {
        Clear(i.at);
        // (turned to look: the pupil's middle goes from straight out to where it looks)
        float3 z = i.mat.z > 0 ? _LookR.xyz : _LookL.xyz, x = float3(1, 0, 0); x -= z * dot(x, z); x /= max(length(x), 1e-6); float3 y = cross(z, x), q = float3(dot(i.rest.xyz, x), dot(i.rest.xyz, y), dot(i.rest.xyz, z));
        float r = length(q.xy), ang = atan2(q.y, q.x), slit = length(float2(q.x * 1.15, q.y * 3.4));
        float rays = 0.5 + 0.16 * Waves(float3(cos(ang) * 6, sin(ang) * 6, r * 1.2)), iris = smoothstep(0.30, 0.42, slit) * (1 - smoothstep(0.55, 1.0, r));
        float v = iris * (0.45 + rays * 0.95), front_ = smoothstep(-0.1, 0.15, q.z);
        float3 c = v < 0.35 ? lerp(float3(0.02, 0, 0), float3(0.22, 0, 0.001), v / 0.35) : v < 0.75 ? lerp(float3(0.22, 0, 0.001), float3(0.85, 0.002, 0.003), (v - 0.35) / 0.4) : lerp(float3(0.85, 0.002, 0.003), float3(1, 0.055, 0.02), saturate((v - 0.75) / 0.25));
        return float4(c * (0.4 + v * 2.2) * front_ * _Eyes, 1 - _There);
    }
    float4 halo(v2f i) : SV_Target
    {
        float3 to = _From.xyz - i.at; to /= max(length(to), 1e-9); float up = dot(i.n / max(length(i.n), 1e-9), to); clip(up);
        Clear(i.at);
        return float4(float3(1, 0.01, 0.01) * 0.14 * up * up * up * _Eyes * (1 + 1.0 * (1 - _Light)), 1);
    }
    float4 distance_(v2f i) : SV_Target { Clear(i.at); return length(i.at - _From.xyz); }
    ENDCG
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Cull Off ZWrite Off ZTest LEqual
        Blend One SrcAlpha, Zero SrcAlpha       // (adds its light; what's behind shows as much as it lets through)
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment back
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment inner
            ENDCG
        }
        Pass
        {
            ZWrite On
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment eyes
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment front
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment halo
            ENDCG
        }
        Pass      // (how far off the nearest of it is)
        {
            BlendOp Min
            Blend One One
            ZTest Always
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment distance_
            ENDCG
        }
    }
    Fallback Off
}
