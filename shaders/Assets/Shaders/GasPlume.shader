Shader "FarFutureWeaponry/GasPlume"
{
    // Far Future Weaponry: a gas giant's air thrown out by a bomb: a ragged crown of it, lit by the sun and, from beneath, by
    // the fire it came from; and the flash where the bomb went off. In the planet's own frame (its radii), on a ball round
    // both, seen from inside or out: worked out along each line of sight, as far as the planet or whatever's in front.
    Properties
    {
        _Noise ("Noise", 3D) = "" {}
        _Hit ("Where it went off", Vector) = (0, 1, 0, 0)
        _Sun ("Sunlight", Vector) = (0, 1, 0, 0)
        _Top ("Cloud tops now", Float) = 1.012
        _Reach ("How far out it has come", Float) = 0
        _Heat ("How hot", Float) = 1
        _Thick ("How thick", Float) = 1
        _Flash ("The flash", Float) = 0
        _Life ("Seconds", Float) = 0
        _Unit ("The ball's size (planet radii)", Float) = 1
        _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Front
            ZTest [_ZTest]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "Gas.cginc"
            float4 _Hit, _Sun;
            float _Top, _Reach, _Heat, _Thick, _Flash, _Life, _Unit;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION) { v2f o; o.pos = UnityObjectToClipPos(vertex); o.dir = vertex.xyz; return o; }

            // How much gas is here (q: from where it went off, a unit its reach). It all flies straight out, so it keeps its shape.
            float Gas(float3 q, out float u)
            {
                u = length(q);
                float3 w = q / max(u, 1e-4);
                float up = dot(w, _Hit.xyz);
                // (some of it flung much further than the rest, in long ragged tongues, few of them flat along the clouds)
                float4 big = GasNoise(w + 5.3, 5.5), ray = GasNoise(w * (1 + 0.9 * u) + 1.7, 6);
                float4 puff = GasNoise(q + float3(0, _Life * 0.012, 0), 7), fine = GasNoise(q + puff.rgb * 0.16, 18);
                float tongue = saturate(2.6 * (0.65 * big.r + 0.35 * ray.g) - 0.75);
                float lean = up + 0.75 * (big.b - 0.5) + 0.45 * (ray.b - 0.5);
                float reach = (0.24 + 0.85 * tongue * tongue + 0.16 * tongue) * (0.22 + 0.78 * smoothstep(0.08, 0.75, lean));
                // (its edge in billows, thinning away at the tips)
                float in_ = 1 - u / max(reach, 1e-3) + 0.75 * (puff.r - 0.5) + 0.40 * (fine.r - 0.5);
                float body = smoothstep(0, 0.55, in_);
                if (body <= 0) return 0;
                float billow = saturate(3.2 * (0.6 * puff.g + 0.4 * fine.r) - 1.15);
                return body * body * (0.30 + 0.95 * billow) * (0.75 + 0.5 * ray.a) * (0.35 + 1.1 * exp(-u * 2.4));
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz * _Unit, ray = normalize(i.dir * _Unit - eye);
                float3 mid = _Hit.xyz * _Top;
                float far_ = GasBlocked(eye, ray), along = -dot(eye, ray), b2 = dot(eye, eye) - along * along;
                if (b2 < _Top * _Top && along > 0) far_ = min(far_, max(0, along - sqrt(_Top * _Top - b2)));
                float3 o = eye - mid;
                float at = -dot(o, ray), off2 = dot(o, o) - at * at, R = 1.35 * _Reach;
                float4 sum = 0;
                if (off2 < R * R && _Reach > 0)
                {
                    float half_ = sqrt(R * R - off2), from = max(0, at - half_), to = min(far_, at + half_);
                    if (to > from)
                    {
                        const int N = 44;
                        float step_ = (to - from) / N;
                        // (each pixel starts somewhere else along its step: grain, not rings)
                        float s = from + step_ * frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715))));
                        [loop] for (int k = 0; k < N; k++, s += step_)
                        {
                            float3 q = (o + ray * s) / _Reach; float u, u2;
                            float gas = Gas(q, u);
                            if (gas <= 0.004) continue;
                            float a = 1 - exp(-gas * step_ / _Reach * 30 * _Thick);
                            // the sun through what's between
                            float shade = Gas(q + _Sun.xyz * 0.10, u2), sun = exp(-shade * 2.2) * saturate(dot(normalize(q * _Reach + mid), _Sun.xyz) * 1.6 + 0.35);
                            float3 col = Toned(lerp(float3(0.30, 0.42, 0.16), float3(0.80, 0.86, 0.52), saturate(gas * 1.2))) * (0.05 + 0.95 * sun);
                            // the fire beneath it, and in its own thickest folds
                            float hot = _Heat * (1.5 * exp(-u * 4.2) + 0.8 * exp(-u * 1.7) * saturate(gas * 1.5 - 0.15));
                            col = col * (1 - 0.6 * saturate(hot)) + GasHot(hot);
                            sum.rgb += (1 - sum.a) * a * col; sum.a += (1 - sum.a) * a;
                            if (sum.a > 0.985) break;
                        }
                    }
                }
                // the flash, unless the planet or something else is in front of it
                // (whether that place itself can be seen from here: its light spreads over the planet round it)
                float3 up_ = eye - mid; float high = dot(normalize(up_), _Hit.xyz), clear_ = smoothstep(-0.10, 0.06, high) * step(0, at) * step(length(up_), GasBlocked(eye, -normalize(up_)));
                float off = sqrt(max(off2, 0)), size = 0.05 + 0.30 * _Flash;
                float light = _Flash * clear_ * (3.0 * exp(-off2 / (size * size)) + 0.8 * exp(-off / 0.22) + 0.25 * exp(-off / 0.7));
                sum.rgb += float3(1.0, 0.97, 0.86) * light;
                if (sum.a + light < 0.002) discard;
                return float4(min(sum.rgb, 8), sum.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
