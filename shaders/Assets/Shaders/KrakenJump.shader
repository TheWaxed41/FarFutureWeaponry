Shader "FarFutureWeaponry/KrakenJump"
{
    // Far Future Weaponry: the Kraken jumps. On a sphere round it: what's behind (and the Kraken itself) bent round it like
    // glass, its colours drawn apart; a green flash as it goes; then a ripple running out through everything. Each pixel's
    // ray passes its middle this near (Krakens); it's shown what lies nearer to it instead.
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        GrabPass { }
        Pass
        {
            ZWrite Off ZTest Always Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _GrabTexture;
            float4 _Bend;       // (how hard; how far out the ripple is, how strong; the flash)
            float _Unit;        // (a Kraken's length here)
            float _Pixel;       // (a pixel, one Kraken off)
            struct v2f { float4 pos : SV_POSITION; float3 view : TEXCOORD0; float3 mid : TEXCOORD1; };
            v2f vert(float4 vertex : POSITION)
            {
                v2f o; o.pos = UnityObjectToClipPos(vertex); o.view = UnityObjectToViewPos(vertex.xyz) / _Unit; o.mid = UnityObjectToViewPos(float3(0, 0, 0)) / _Unit; return o;
            }
            float3 Seen(float3 at)
            {
                float4 g = ComputeGrabScreenPos(mul(UNITY_MATRIX_P, float4(at * _Unit, 1))); return tex2Dlod(_GrabTexture, float4(saturate(g.xy / g.w), 0, 0)).rgb;
            }
            float4 frag(v2f i) : SV_Target
            {
                float3 d = i.view / max(length(i.view), 1e-6); float along = dot(i.mid, d), off = max(length(i.mid), 1e-6);
                float3 q = d * along - i.mid; float r = max(length(q), 1e-5), front = smoothstep(0.05, 0.5, along / off);
                if (front <= 0) return float4(Seen(d * off), 1);
                float edge = front * (1 - smoothstep(6.5, 8.5, r));
                float x = (r - _Bend.y) / (0.22 + 0.10 * _Bend.y), wave = exp(-x * x);
                float bent = edge * (_Bend.x * 0.80 * r * r * r / ((r * r + 0.60) * (r * r + 0.60)) * exp(-r / 1.6) + _Bend.z * 0.40 * x * wave);
                float3 c;
                c.r = Seen(i.mid + q * ((r - bent * 0.72) / r)).r; c.g = Seen(i.mid + q * ((r - bent) / r)).g; c.b = Seen(i.mid + q * ((r - bent * 1.32) / r)).b;
                float f = _Bend.w * front, wide = max(0.35 + 0.9 * (1 - _Bend.w), 3 * _Pixel * off), y = r / wide;
                c += float3(0.62, 1.0, 0.74) * 1.5 * f * exp(-2.4 * y) + float3(0.10, 0.85, 0.36) * 0.55 * f * exp(-r / 1.3) * edge;
                c += float3(0.12, 0.80, 0.38) * 0.16 * _Bend.z * wave * edge;
                // (a faint light where space is bent the most)
                float rim = (r - 0.80) / 0.16; c += float3(0.10, 0.62, 0.42) * 0.16 * _Bend.x * _Bend.x * exp(-rim * rim) * edge;
                return float4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
