Shader "FarFutureWeaponry/MoltenCore"
{
    // Far Future Weaponry: a gas giant's core, laid bare: molten, with dark plates of crust adrift on it. On a sphere of
    // radius 1, its surface. Second pass: the glow round it.
    Properties
    {
        _Noise ("Noise", 3D) = "" {}
        _Sun ("Sunlight", Vector) = (0, 1, 0, 0)
        _Heat ("Just laid bare", Float) = 0
        _Life ("Seconds", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "IgnoreProjector"="True" }
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Gas.cginc"
        float4 _Sun;
        float _Heat, _Life;
        struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
        v2f vert(float4 vertex : POSITION) { v2f o; o.pos = UnityObjectToClipPos(vertex); o.dir = vertex.xyz; return o; }
        v2f vertHalo(float4 vertex : POSITION) { v2f o; o.dir = vertex.xyz * 1.6; o.pos = UnityObjectToClipPos(float4(o.dir, 1)); return o; }
        float3 Eye() { return mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz; }
        // How high the crust stands (radii): plates, ridges and rubble, dropping away at the seams.
        void Ground(float3 d, out float high)
        {
            float4 mid = GasNoise(d, 24), fine = GasNoise(d, 90), tiny = GasNoise(d, 330), grit = GasNoise(d, 1300);
            high = 0.010 * mid.r + 0.0042 * (fine.g - 0.5 * fine.a) + 0.0014 * (tiny.g - 0.5 * tiny.a) + 0.00034 * grit.g;
        }
        ENDCG
        Pass
        {
            ZWrite On
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir), v = normalize(Eye() - i.dir);
                // (its light and shade: how high the ground is, here and a step each way)
                float step_ = clamp(_Pixel * 1.5, 0.00004, 0.004), high, there;
                float3 x = normalize(cross(d, abs(d.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0))), y = cross(d, x);
                float3 n = d;
                Ground(d, high);
                Ground(normalize(d + x * step_), there); n -= x * (there - high) / step_;
                Ground(normalize(d + y * step_), there); n -= y * (there - high) / step_;
                n = normalize(n);
                float t = _Life * 0.0015;
                float3 w = GasNoise(d + float3(0, t, 0), 5).rgb - 0.5;
                float4 big = GasNoise(d + w * 0.22 + t, 9), mid = GasNoise(d + w * 0.12 - t, 24), fine = GasNoise(d + w * 0.05, 90), tiny = GasNoise(d + w * 0.02, 330), grit = GasNoise(d, 1300);
                // crust where it has cooled, split by glowing seams
                float crust = smoothstep(0.34, 0.52, big.r * 0.7 + mid.g * 0.3 - 0.35 * _Heat);
                // (up close: cracks across the plates, smaller and smaller, and rafts of crust on what's still liquid)
                float near = smoothstep(0.004, 0.0006, _Pixel);
                float seam = pow(big.a, 3) * 1.1 + pow(mid.a, 4) * 0.7 + pow(fine.a, 5) * (0.35 + 0.35 * near) + pow(tiny.a, 6) * 0.45 * near * (0.3 + mid.r);
                float raft = near * smoothstep(0.50, 0.66, fine.r * 0.6 + tiny.g * 0.4) * (1 - 0.6 * _Heat);
                float heat = lerp(0.55 + 0.45 * mid.r, 0.05 + 0.65 * seam, crust) * (0.8 + 0.4 * fine.r) * (0.75 + 0.5 * tiny.r) * (0.85 + 0.3 * grit.r);
                heat *= 1 - 0.72 * raft * (1 - crust) * (1 - pow(tiny.a, 3));
                heat += 0.6 * saturate(_Pixel * 8);        // (far off, a spark: its seams too fine to see)
                float3 col = GasHot(heat * (1 + 0.8 * _Heat)) * 0.9;
                float rock = 0.07 + 0.13 * fine.g + 0.12 * tiny.g + 0.10 * grit.g, solid = max(crust, raft * 0.8);
                col += rock * float3(1.0, 0.88, 0.78) * solid * saturate(dot(n, _Sun.xyz)) * 0.9;
                // (and lit by the lava round it: most on slopes that face away from straight up)
                col += rock * float3(1.0, 0.34, 0.07) * solid * (0.35 + 3.0 * saturate(1 - dot(n, d))) * (0.4 + 1.3 * big.a) * 0.8;
                col += float3(1.0, 0.45, 0.12) * pow(1 - saturate(dot(d, v)), 3) * 0.55;
                return float4(col, 1);
            }
            ENDCG
        }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Front
            CGPROGRAM
            #pragma vertex vertHalo
            #pragma fragment frag
            #pragma target 3.5
            float4 frag(v2f i) : SV_Target
            {
                float3 eye = Eye(), ray = normalize(i.dir - eye);
                // (how much of the glow along this ray is ahead of the eye: all of it from outside, less and less looking away
                // from low over it. Cut off where the core was behind the eye, it had an edge as sharp as a knife's)
                float mid = -dot(eye, ray), off = length(eye + ray * mid) - 1;
                if (mid > 0 && off < 0) discard;
                float ahead = 0.5 + 0.5 * mid / sqrt(mid * mid + 0.10);
                float glow = ahead * (0.55 * exp(-max(off, 0) / 0.05) + 0.30 * exp(-max(off, 0) / 0.18)) * smoothstep(0.58, 0.20, off) * (1 + _Heat);
                return float4(float3(1.0, 0.42, 0.10) * glow, 0);
            }
            ENDCG
        }
    }
    Fallback Off
}
