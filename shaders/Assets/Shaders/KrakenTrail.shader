Shader "FarFutureWeaponry/KrakenTrail"
{
    // Far Future Weaponry: what the Kraken leaves behind as it jumps: one straight glowing cord out past the edge of the
    // system, made of what its body is: green threads twisting round one another, and sparks. On a ribbon that always faces
    // whoever looks. Lengths in Krakens; its object's +Z is the way it went. However far off, it's never thinner than a pixel
    // or two; and past the furthest the camera draws, it's drawn all the same.
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ZWrite Off ZTest LEqual Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _Trail;      // (how bright, how white, how wide, its age (s))
            float _Pixel, _Length;
            struct v2f { float4 pos : SV_POSITION; float4 at : TEXCOORD0; };     // (along, across, half as wide as it's drawn)
            v2f vert(float4 vertex : POSITION)
            {
                v2f o; float s = vertex.z; float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz, to = eye - float3(0, 0, s);
                float3 across = float3(-eye.y, eye.x, 0); float l = length(across); across = l > 1e-5 ? across / l : float3(1, 0, 0);
                float h = max(_Trail.z * 1.9, length(to) * _Pixel * 2.2);
                o.pos = UnityObjectToClipPos(float4(across * (vertex.y * h), 0) + float4(0, 0, s, 1)); o.at = float4(s, vertex.y * h, h, 0);
                #if defined(UNITY_REVERSED_Z)
                o.pos.z = max(o.pos.z, o.pos.w * 1e-7);
                #else
                o.pos.z = min(o.pos.z, o.pos.w * 0.9999999);
                #endif
                return o;
            }
            float2 Rand(float2 c) { float3 p = frac(float3(c.xyx) * float3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yzx + 33.33); return frac((p.xx + p.yz) * p.zy); }
            float4 frag(v2f i) : SV_Target
            {
                float s = i.at.x, x = i.at.y, wide = max(_Trail.z, i.at.z / 1.9), dx = max(fwidth(x), 1e-6), ds = max(fwidth(s), 1e-6), t = _Trail.w;
                // (it sways a little more as it ages)
                float near_ = 1 - smoothstep(0.3, 1.5, ds);
                x += near_ * min(t, 300) * 0.0004 * (sin(s * 0.9 + t * 0.05) + sin(s * 2.3 - t * 0.04 + 1));
                float y = x / wide, body = exp(-y * y * 2.6), core = exp(-y * y * 26);
                // its threads: finer than a pixel, they melt into its glow
                float threads = 0, fine = 0.022 * wide;
                for (int k = 0; k < 16; k++)
                {
                    float2 r = Rand(float2(k, 7)); float often = (0.9 + 4.5 * r.x * r.x) * (k % 2 == 0 ? 1 : -1), a = s * often + 6.283 * r.y + 1.3 * sin(s * (0.5 + 0.6 * r.y) + k * 1.7) + t * 0.03 * often;
                    float clear_ = 1 - smoothstep(0.4, 1.6, ds * abs(often)), w = max(fine * (0.7 + r.x), dx * 0.7), u = (x - wide * (0.10 + 0.85 * frac(k * 0.618)) * sin(a)) / w;
                    threads += lerp(0.045 * body, exp(-u * u) * fine / w * (0.65 + 0.35 * cos(a)), clear_);
                }
                // sparks
                float2 g = float2(s / wide * 1.3, y * 5), cell = floor(g), r = Rand(cell), o = g - cell - (0.25 + 0.5 * Rand(cell + 91.7));
                float seen = 1 - smoothstep(0.15, 0.6, max(dx / wide * 5, ds / wide * 1.3)), spark = r.x > 0.62 ? (1 - smoothstep(0.02, 0.20, length(o))) * (0.6 + 0.4 * sin(t * 2.5 + r.y * 40)) * seen * body : 0;
                float3 green = float3(0.07, 0.72, 0.31), mint = float3(0.45, 1.0, 0.66);
                float3 c = green * (0.30 * body + 0.55 * core) + lerp(green, mint, 0.55) * threads * 0.85 + float3(0.80, 1, 0.60) * spark * 1.9;
                c += float3(0.75, 1, 0.85) * _Trail.y * (core * 1.2 + body * 0.35);
                // (drawn wider than it is, or it'd be lost from far off and on the map: and brighter)
                float thin = 1 + 1.3 * saturate(1 - _Trail.z * 1.9 / i.at.z), e = saturate(1 - abs(i.at.y) / i.at.z);
                float ends = smoothstep(0, 1.8, s) * (1 - smoothstep(0.3, 1, s / _Length));
                return float4(c * _Trail.x * thin * smoothstep(0, 0.35, e) * ends, 0);
            }
            ENDCG
        }
    }
    Fallback Off
}
