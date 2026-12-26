Shader "FarFutureWeaponry/GasStrike"
{
    // Far Future Weaponry: a gas giant (Jool) as the superlaser strikes it. It takes the finished picture of the planet,
    // clouds, haze and all, whatever drew them, and draws it again: its bands moved by the shockwaves and round the hole,
    // torn and lit from beneath, the hole bored down through them, lightning at its edge; at the end, swollen and blazing.
    // On a sphere bigger than the planet, in the body's own frame (radii).
    Properties
    {
        _Noise ("Noise", 3D) = "" {}
        _Hit ("Strike", Vector) = (0, 1, 0, 0)
        _AxisX ("Across it", Vector) = (1, 0, 0, 0)
        _AxisY ("And the other way", Vector) = (0, 0, 1, 0)
        _Sun ("Sunlight", Vector) = (0, 1, 0, 0)
        _Top ("Cloud tops", Float) = 1.012
        _Hole ("Hole's radius (rad)", Float) = 0
        _Depth ("Its depth", Float) = 0
        _Glow ("Glow reaches (rad)", Float) = 0
        _Swell ("Swollen", Float) = 0
        _Flare ("Blazing", Float) = 0
        _Life ("Seconds", Float) = 0
        _Wound ("Struck by a bomb: its air torn out this far round (rad)", Float) = 0
        _HasDepth ("The camera keeps a depth picture", Float) = 0
        _Cull ("Cull", Float) = 2
        _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        GrabPass { }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]
            ZTest [_ZTest]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "Gas.cginc"
            sampler2D _GrabTexture, _CameraDepthTexture;
            float4 _Hit, _AxisX, _AxisY, _Sun;
            float4 _Wave[4];        // each ring's: how far round, how far it moves the clouds, its width (rad)
            float _Top, _Hole, _Depth, _Glow, _Swell, _Flare, _Life, _HasDepth, _Wound;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION) { v2f o; o.pos = UnityObjectToClipPos(vertex); o.dir = vertex.xyz; return o; }

            float hash(float2 p) { float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
            float jag(float x, float seed) { float i = floor(x), f = x - i; return lerp(hash(float2(i, seed)), hash(float2(i + 1, seed)), f) - 0.5; }

            // The picture where a place on (or over) the planet is seen; or, with the ship in the way there, where it would be.
            float3 Seen(float3 at, float3 here)
            {
                float4 c = UnityObjectToClipPos(float4(at, 1));
                if (_HasDepth > 0.5)
                {
                    float4 s = ComputeScreenPos(c);
                    if (Linear01Depth(tex2Dlod(_CameraDepthTexture, float4(s.xy / s.w, 0, 0)).r) < 0.99) c = UnityObjectToClipPos(float4(here, 1));
                }
                float4 g = ComputeGrabScreenPos(c);
                return tex2Dlod(_GrabTexture, float4(g.xy / g.w, 0, 0)).rgb;
            }

            // How much of what's here is its rings, in front of anything this far off.
            sampler2D _RingTex;
            float4 _RingUp, _Ring;      // (square to them; how far out they start and end, and where on their picture that is)
            float RingOver(float3 eye, float3 ray, float before)
            {
                if (_Ring.y <= 0) return 0;
                float lean = dot(ray, _RingUp.xyz), s = -dot(eye, _RingUp.xyz) / (abs(lean) < 1e-5 ? 1e-5 : lean), r = length(eye + ray * s);
                if (s <= 0 || s > before || r < _Ring.x || r > _Ring.y) return 0;
                return tex2Dlod(_RingTex, float4(lerp(_Ring.z, _Ring.w, (r - _Ring.x) / (_Ring.y - _Ring.x)), 0.5, 0, 0)).a;
            }

            // Past the hole's wall or its bottom (u: how deep, 0-1).
            bool Past(float3 x, float S, float mouth, inout float u)
            {
                u = (S - length(x)) / max(_Depth, 1e-3);
                float n = GasNoise(x, 5).r - 0.5, wall = mouth * pow(saturate(1 - u), 0.62) * (1 + 0.5 * n * saturate(u * 4));
                return length(x - _Hit.xyz * dot(x, _Hit.xyz)) > wall || u >= 1 || u < 0;
            }

            // The hole: down in from its mouth to its glowing wall.
            float3 Funnel(float3 p, float3 ray, float S, float wide)
            {
                float mouth = sin(wide) * S, most = 2 * mouth + _Depth, step = most / 26, s = 0, u = 0;
                float3 x = p;
                [loop] for (int k = 0; k < 26; k++)
                {
                    s += step;
                    if (Past(p + ray * s, S, mouth, u)) break;
                }
                // (halving back to the wall)
                [loop] for (int j = 0; j < 5; j++) { step *= 0.5; s += Past(p + ray * s, S, mouth, u) ? -step : step; }
                Past(p + ray * s, S, mouth, u);
                x = p + ray * s;
                u = saturate(u);
                // round and down, turning faster the deeper
                float turn = _Life * (0.25 + 0.9 * u) + u * 3.5;
                float2 q = float2(dot(x, _AxisX.xyz), dot(x, _AxisY.xyz)), cs = float2(cos(turn), sin(turn));
                q = float2(q.x * cs.x - q.y * cs.y, q.x * cs.y + q.y * cs.x);
                float3 y = float3(q.x, dot(x, _Hit.xyz) + _Life * 0.05, q.y);
                float4 big = GasNoise(y, 5), fine = GasNoise(y + big.rgb * 0.12, 14);
                float shelf = 0.5 + 0.5 * sin(u * 30 + big.g * 11);
                float light = saturate(dot(normalize(p), _Sun.xyz) * 1.4 + 0.1);
                float boil = 0.35 * fine.a + 0.65 * big.a;
                float3 col = Toned(float3(0.55, 0.70, 0.40)) * (0.35 + 0.9 * fine.r) * light * pow(1 - u, 3);
                col += GasHot((0.22 + 1.25 * pow(u, 0.8)) * (0.35 + 0.55 * shelf * big.r + 1.0 * boil));
                return col + float3(1, 0.92, 0.70) * pow(u, 3.5) * 1.1;
            }

            // Lightning in the clouds round the hole's edge: a few jagged bolts at a time, each gone in a moment.
            float3 Bolts(float a, float edge, float round_)
            {
                float reach = 0.10 + 0.55 * edge, x = (a - edge) / reach;
                if (x < -0.12 || x > 1) return 0;
                float line_ = 0, sheet = 0;
                // (each bolt has its own slice of the way round, but its light reaches well into the next ones': those looked at
                // too, and all of it gone before it could be cut off)
                for (int j = 0; j < 9; j++)
                {
                    float k = floor(j / 3.0), beside = j - 3 * k - 1;
                    float N = 7 + 4 * k, c = round_ * 0.15915494 * N + k * 0.37, cell = floor(c) + beside, over = frac(c) - beside - 0.5;
                    cell -= N * floor(cell / N);
                    float beat = _Life * (3.5 + 1.5 * k) + hash(float2(cell, k + 3)) * 9, tick = floor(beat), id = tick * 7.13 + cell * 3.7 + k;
                    if (hash(float2(id, 1.7)) < 0.62) continue;
                    float fade = exp(-(beat - tick) * 3.5) * (0.7 + 0.3 * sin(beat * 60)), length_ = 0.35 + 0.65 * hash(float2(id, 5.1));
                    float bend = 0.55 * jag(x * 4 + 9, id) + 0.28 * jag(x * 11, id + 2) + 0.12 * jag(x * 27, id + 4);
                    float off = abs(over - bend * 0.7) / N * 6.2831853 * sin(max(a, 0.01));
                    float fork = abs(over - bend * 0.7 - (0.5 * jag(x * 9, id + 6) + 0.6 * (hash(float2(id, 8)) - 0.5)) * saturate((x - 0.3) * 1.5)) / N * 6.2831853 * sin(max(a, 0.01));
                    float on = fade * smoothstep(length_, length_ * 0.55, x) * smoothstep(1.45, 0.75, abs(over)) * smoothstep(-0.12, 0.03, x), thin = 0.0022 + _Pixel * 0.7;
                    line_ += on * (exp(-off / thin) + 0.6 * exp(-fork / thin) * step(0.3, x));
                    sheet += on * (exp(-off / 0.035) + 0.4 * exp(-off / 0.08)) * 0.45;
                }
                return float3(0.92, 0.97, 1.0) * line_ * 1.6 + float3(0.50, 0.80, 0.85) * sheet;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz, ray = normalize(i.dir - eye);
                float R = _Top, S = R * (1 + _Swell), out_ = length(eye), mid = -dot(eye, ray);
                float3 q = eye + ray * mid;
                float b = length(q), first = GasBlocked(eye, ray);
                if (mid <= 0 && out_ > S) discard;
                if (b >= S)
                {
                    // beside it: its haze moved out with it, and its light
                    if (first < mid) discard;
                    float off = b / S - 1;
                    float halo = _Flare * (0.85 * exp(-off / 0.025) + 0.40 * exp(-off / 0.10));
                    float some = saturate(_Swell * 200) * (1 - smoothstep(0.18, 0.28, off));
                    if (some <= 0) discard;
                    float3 beside = Seen(q / (1 + _Swell), q) + Toned(float3(0.35, 0.95, 0.42)) * halo + halo * halo * 0.15;
                    return float4(lerp(beside, Seen(q, q), RingOver(eye, ray, 1e9)), some);
                }
                float t = max(0, mid - sqrt(S * S - b * b));
                if (first < t) discard;
                float3 p = eye + ray * t, d = normalize(p);
                float c = clamp(dot(d, _Hit.xyz), -1, 1), a = acos(c);
                float3 away = (d * c - _Hit.xyz) / max(sqrt(1 - c * c), 1e-3);      // (round, away from the strike)
                // the hole drags the clouds round with it: as fast as itself at its edge, less and less further out
                float drag = exp(-max(a - _Hole, 0) / (0.05 + 0.30 * _Hole)), turned = (_Life * 0.25 + 0.6) * drag;
                float3 e = d * cos(turned) + cross(_Hit.xyz, d) * sin(turned) + _Hit.xyz * c * (1 - cos(turned));
                float4 n = GasNoise(e + float3(0, _Life * 0.004, 0), 3), m = GasNoise(e * float3(1, 2.6, 1), 6);

                // the bands: moved by each ring as it passes, pushed aside by the hole, and stirred up behind the first ring
                float slide = 0, crest = 0;
                for (int k = 0; k < 4; k++)
                {
                    float x = (a - _Wave[k].x + 0.05 * (n.r - 0.5)) / max(_Wave[k].z, 1e-3), hump = exp(-x * x);
                    slide += _Wave[k].y * hump; crest += _Wave[k].y * hump * (0.35 + x) * 11;
                }
                float edge = _Hole * (1 + 0.30 * (n.g - 0.5) + 0.12 * (m.g - 0.5));
                float torn = smoothstep(0, 0.6, _Wave[0].x - a);
                float back = slide + min(0.55 * _Hole * exp(-max(a - _Hole, 0) / 0.22), a * 0.8);
                float3 round_ = cross(_Hit.xyz, d);
                float3 dd = d * cos(back) - away * sin(back) + round_ * 0.35 * drag + (float3(n.b, n.a, m.b) - 0.5) * 0.055 * torn;
                dd = normalize(dd);
                // (never from round the planet's edge)
                float3 up = eye / out_; float see = dot(dd, up), least = min(R / out_, 0.9999);
                if (see < least) dd = up * least + normalize(dd - up * see) * sqrt(1 - least * least);
                float3 col = Seen(dd * R, d * R);

                // lit from beneath: most where the clouds are thin, brightest towards the hole
                float sun = saturate(dot(d, _Sun.xyz) * 1.4 + 0.1), grey = dot(col, float3(0.3, 0.6, 0.1));
                float lit = saturate((_Glow - a - (n.r - 0.5) * 0.7) / 0.35), close = exp(-max(a - edge, 0) / 0.40);
                float bands = GasNoise(float3(e.x * 0.5, e.y * 3.2 + (n.b - 0.5) * 0.35, e.z * 0.5), 4).g;
                // (near the hole its streaks run round it, like the ones on its wall)
                float3 y = float3(dot(e, _AxisX.xyz), a * 5, dot(e, _AxisY.xyz));
                float4 streak = GasNoise(float3(y.x, y.y + n.g * 0.5, y.z) * 0.8, 6);
                float whirl = drag * saturate(_Hole * 8);
                bands = lerp(bands, streak.g * 0.55 + streak.a * 0.35 + 0.08, whirl * 0.85);
                float thin = saturate(0.15 + 1.5 * (bands - 0.30) - 0.35 * grey);
                float tear = smoothstep(0.52, 0.95, m.r + 0.18 * close + 0.14 * max(crest, 0)) * torn;     // (soft: gaps in the clouds, not cracks)
                float beat = 0.9 + 0.1 * sin(_Life * 5 + n.g * 9);
                float heat = lit * beat * (thin * (0.42 + 0.60 * close) + 0.22 * close + tear * (0.35 + 0.35 * close));
                col *= 1 - lit * (0.35 + 0.35 * tear);
                // the rings: bright in front, dark behind, as they lift the clouds into the sun
                col *= 1 + clamp(crest, -0.55, 0.8) * 0.9;
                col += Toned(float3(0.80, 0.95, 0.72)) * max(crest, 0) * 0.28 * sun;
                heat += max(crest, 0) * 0.35 * lit;
                heat = lerp(heat, lit * beat * (0.06 + 1.5 * pow(streak.a, 1.6) * (0.35 + streak.g)), whirl * 0.8);
                // the hole's lip, piled up
                float lip = (a - edge * 1.06) / (0.10 * edge + 0.004); lip = exp(-lip * lip) * (0.3 + 0.7 * streak.r);
                col += Toned(float3(0.85, 0.98, 0.78)) * 0.22 * sun * lip;
                heat += 1.3 * exp(-a / (0.02 + 0.10 * _Hole)) * saturate(1 - _Hole * 4);       // (as it goes in)
                if (_Wound > 0)
                {
                    // a bomb's: no hole, but the clouds torn away in rags all round it, and the fire under them bare
                    float w = a / (_Wound * (0.72 + 0.45 * n.r + 0.35 * m.g)), bare = smoothstep(1.05, 0.35, w), rags = saturate(bare * 1.5 - 0.75 * m.r * (1 - bare) - 0.25);
                    col *= 1 - 0.75 * rags;
                    heat += rags * beat * (0.30 + 1.1 * m.a * m.a + 0.9 * exp(-w * w * 6)) + 0.35 * bare * tear;
                }
                col += GasHot(1.25 * (1 - exp(-heat)));
                // (the clouds go over its edge in rags, thinner and thinner)
                float in_ = saturate((edge - a) / max(edge * 0.42, 1e-3)), inside = smoothstep(0, 1, saturate(in_ * 1.9 - (1 - in_) * 0.9 * saturate(streak.r * 0.8 + streak.a * 0.5)));
                if (inside > 0) col = lerp(col, Funnel(p, ray, S, max(edge, 0.002)), inside);
                col += Bolts(a, max(edge, 0.6 * _Wound), atan2(dot(d, _AxisY.xyz), dot(d, _AxisX.xyz)));

                // about to burst: light coming out everywhere, most at its bands' gaps, then all over
                float rim = pow(b / S, 6);
                // (its fire goes under a green light that swallows it all)
                col = lerp(col, Toned(float3(0.30, 0.95, 0.40)) * (0.15 + 0.75 * dot(col, float3(0.4, 0.4, 0.2))), 0.8 * _Flare) + (GasHot(0.35 * thin) + Toned(float3(0.22, 0.95, 0.40)) * (0.20 + 0.55 * thin + 0.45 * rim)) * _Flare + Toned(float3(0.75, 1, 0.80)) * pow(_Flare, 4) * 0.25;
                // (its rings, where they pass in front, stay as they were)
                float over = RingOver(eye, ray, t);
                if (over > 0) col = lerp(col, Seen(p, p), over);
                return float4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
