Shader "FarFutureWeaponry/ChunkTerrain"
{
    // Far Future Weaponry: what's left of a planet (Kerbin's KSC piece and all the others), its terrain close up and its scaled body far off alike.
    // Two kinds of ground, told apart by the vertex colour's g. Everything's worked out per pixel from where it is from
    // Kerbin's old centre (_ToPlanet), so it's the same however coarse the mesh is there:
    // - the KSC face: a map made by the plugin (ChunkField.Bake): brightness (r), distance to the nearest crack's edge (g:
    //   0.5 on it, more inside, _CrackSpan m either way), the slope of its craters and cracks (b, a);
    // - the broken sides: rock in layers (they lay round Kerbin's centre), weathered, with a bumped surface; towards the
    //   core still molten between darker, cooler plates.
    // Vertex colours: brightness (r), on the KSC face (g), once a sea bed (b), molten (a). Noise fades out before it's finer than a pixel.
    Properties
    {
        _Map ("Map of the KSC face", 2D) = "grey" {}
        _HasMap ("Map ready", Float) = 0
        _MapScale ("Map: 1 / (2 x its reach)", Float) = 0.6
        _Slope ("Slopes drawn at any distance (scaled body)", Float) = 0
        _Glow ("Molten colour", Color) = (1, 0.40, 0.07, 1)
        _GlowPower ("Glow", Float) = 3
        _Detail ("Detail strength", Float) = 0.30
        _CrackSpan ("Map: distance to a crack's edge, most (m)", Float) = 800
        _MapWide ("Map laid out round (stereographic: a wide face)", Float) = 0
        _LandTint ("The rock's tint", Color) = (1, 0.98, 0.95, 1)
        _SeaTint ("Its old sea beds'", Color) = (0.70, 0.80, 0.90, 1)
        _SideTint ("Its bare rock's: broken sides and loose rocks", Color) = (1, 0.98, 0.95, 1)
        _Unit ("How small its planet is (Kerbin: 1; half as big: 2)", Float) = 1
        _Ice ("Ice in its layers", Float) = 0
        _Own ("Its planet's own colours, laid out by longitude and latitude", 2D) = "grey" {}
        _HasOwn ("It has them", Float) = 0
        _OwnOnto ("Longitude to u (times, plus), latitude to v", Vector) = (1, 0.5, 1, 0.5)
        _Loose ("A loose rock (no layers, nor core)", Float) = 0
        _Heat ("Just broken off: its sides glowing, its face not yet weathered", Float) = 0
        _PlanetOpacity ("Opacity (KSP sets it; unused)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface surf Lambert vertex:vert fullforwardshadows
        #pragma target 3.0
        sampler2D _Map, _Own;
        float4x4 _OwnTurn;      // the terrain's frame to its picture's
        float4x4 _ToPlanet;     // world to the planet's own frame (m from its centre)
        float4 _MapU, _MapV, _MapC;
        float4 _Glow;
        float _GlowPower, _Detail, _HasMap, _MapScale, _Slope, _CrackSpan, _Loose, _MapWide, _Heat, _Unit, _Ice, _HasOwn;
        float4 _LandTint, _SeaTint, _SideTint, _OwnOnto;
        struct Input { float4 col; float3 worldPos; float3 worldNormal; INTERNAL_DATA };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.col = v.color;
            float3 other = abs(v.normal.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0);
            v.tangent = float4(normalize(cross(v.normal, other)), 1);
        }

        float hash(float3 p) { p -= floor(p / 1024) * 1024; p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float noise(float3 x)
        {
            float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
            return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
        }
        // (turned by these, so the sizes' grids don't line up)
        static const float3x3 T1 = float3x3(0.36, 0.48, -0.8, -0.8, 0.6, 0, 0.48, 0.64, 0.6);
        static const float3x3 T2 = float3x3(0.6, 0, 0.8, 0.64, 0.6, -0.48, -0.48, 0.8, 0.36);
        // noise of this size (m), centred on 0, gone where it's only a few pixels across (its grid would show)
        float grain(float3 p, float size, float pixel)
        {
            float seen = saturate(2 - 8 * pixel / size);
            return seen > 0 ? (noise(mul(T1, p) / size) - 0.5) * seen : 0;
        }

        // a bumpy surface of this size (m): its slope (xyz) and height (w), gone where a pixel can't show it
        float4 bump(float3 p, float size, float pixel, float3x3 t)
        {
            float seen = saturate(2 - 8 * pixel / size);
            if (seen <= 0) return 0;
            float3 x = mul(t, p) / size, i = floor(x), f = frac(x);
            float3 u = f * f * (3 - 2 * f), du = 6 * f * (1 - f);
            float a = hash(i), b = hash(i + float3(1,0,0)), c = hash(i + float3(0,1,0)), d = hash(i + float3(1,1,0));
            float e = hash(i + float3(0,0,1)), g = hash(i + float3(1,0,1)), h = hash(i + float3(0,1,1)), k = hash(i + float3(1,1,1));
            float k1 = b - a, k2 = c - a, k3 = e - a, k4 = a - b - c + d, k5 = a - c - e + h, k6 = a - b - e + g, k7 = b + c + e - a - d - g - h + k;
            float v = a + k1 * u.x + k2 * u.y + k3 * u.z + k4 * u.x * u.y + k5 * u.y * u.z + k6 * u.z * u.x + k7 * u.x * u.y * u.z;
            float3 s = du * float3(k1 + k4 * u.y + k6 * u.z + k7 * u.y * u.z, k2 + k5 * u.z + k4 * u.x + k7 * u.z * u.x, k3 + k6 * u.x + k5 * u.y + k7 * u.x * u.y);
            return float4(mul(s, t), v - 0.5) * seen;
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            // (in Kerbin's metres: all that's drawn is as big for a small moon as it is for Kerbin)
            float3 p = mul(_ToPlanet, float4(IN.worldPos, 1)).xyz * _Unit;
            float3 dx = ddx(p), dy = ddy(p);
            float pixel = max(length(dx), length(dy));
            float from = length(p);                 // (from Kerbin's old centre)
            float3 d = p / max(from, 1);
            float3 wn = WorldNormalVector(IN, float3(0, 0, 1));
            float face = saturate(IN.col.g * 6 - 2.5), side = 1 - face;      // (a sharp rim between the two)

            float big = grain(p, 2300, pixel), mid = grain(p, 420, pixel), small = grain(p, 95, pixel), fine = grain(p, 21, pixel), grit = grain(p, 5, pixel);
            // (finer than the planet's own frame can hold: world space, which nobody can track at this size)
            float sand = grain(IN.worldPos, 0.7, pixel / _Unit);

            // ---- the KSC face ----
            float cosine = dot(d, _MapC.xyz);
            float up = _MapWide > 0.5 ? max(1 + cosine, 0.3) * 0.5 : max(cosine, 0.35);
            float2 uv = float2(dot(d, _MapU.xyz), dot(d, _MapV.xyz)) / up * _MapScale + 0.5;
            float4 m = tex2D(_Map, uv);
            // its planet's own colours there (the seam where the longitudes meet: whichever way round doesn't jump)
            float3 od = mul((float3x3)_OwnTurn, d);
            float lon = atan2(od.z, od.x) * 0.15915494 * _OwnOnto.x + _OwnOnto.y, lon0 = frac(lon), lon1 = frac(lon + 0.5) - 0.5;
            float2 at = float2(fwidth(lon0) <= fwidth(lon1) + 1e-6 ? lon0 : lon1, asin(clamp(od.y, -1, 1)) * 0.31830989 * _OwnOnto.z + _OwnOnto.w);
            float3 own = tex2D(_Own, at).rgb;
            // how far (m) outside the nearest crack's edge; the edge itself broken up a little, by what's big enough to see
            float off = (0.5 - m.g) * 2 * _CrackSpan + 520 * big + 190 * mid + 60 * small + 16 * fine;
            float soft = max(pixel, 0.5) * 0.75;
            float in1 = saturate(0.5 - off / (2 * soft));                    // (as sharp as a pixel, at any distance)
            float deep = saturate(-off / 380);
            float crack = in1 * (0.42 + 0.58 * deep);
            float mapGrey = m.r * 0.6;
            float hasMap = _HasMap * face;
            float grey = lerp(IN.col.r, mapGrey, hasMap);
            float glow = lerp(IN.col.a, crack, hasMap) * (1 - _Heat * face);     // (its own cracks come as the strike's cool)
            grey = lerp(grey, 0.29, 0.8 * _Heat * face);

            // ---- the broken sides ----
            float3 bumps = 0; float hollow = 0, ice = 0;
            if (side > 0.001)
            {
                float4 b1 = bump(p, 9000, pixel, T1), b2 = bump(p + 311, 2600, pixel, T2), b3 = bump(p + 97, 700, pixel, T1), b4 = bump(p, 190, pixel, T2), b5 = bump(p + 31, 48, pixel, T1), b6 = bump(p, 11, pixel, T2);
                bumps = (b1.xyz * 0.30 + b2.xyz * 0.42 + b3.xyz * 0.45 + b4.xyz * 0.42 + b5.xyz * 0.35 + b6.xyz * 0.25) * side;
                hollow = (0.5 * b1.w + 0.8 * b2.w + 0.7 * b3.w + 0.6 * b4.w + 0.5 * b5.w) * side;
                // layers, thick and thin, not quite even
                float level = from + 9000 * b1.w + 2200 * b2.w + 500 * b3.w;
                float thick = noise(float3(level / 11000, 3.5, 7.5)) - 0.5, thin = (noise(float3(level / 2300, 9.5, 1.5)) - 0.5) * saturate(2 - 4 * pixel / 2300);
                float layers = (0.90 * thick + 0.55 * thin) * (1 - _Loose);
                grey = lerp(grey, IN.col.r * (1 + layers + 0.9 * hollow), side);
                // ice between the layers of rock, more of it further out
                float band = noise(float3(level / 26000, 5.5, 2.5)) + 0.35 * thin + 0.25 * hollow;
                ice = _Ice * (1 - _Loose * 0.5) * smoothstep(0.47, 0.55, band + 0.30 * smoothstep(3.0e5, 5.7e5, from) - 0.12);
                // the core: molten between plates
                float core = smoothstep(3.0e5, 0.75e5, from) * (1 - _Loose);
                float plates = abs(noise(p / 14000 + 5) + 0.45 * noise(p / 5200) - 0.72) * 3.2 + 0.35 * abs(b3.w);
                float molten = saturate(core * 1.7 - plates * (1.25 - 0.8 * core));
                molten = max(molten, _Heat * saturate(0.46 + 1.1 * hollow + 0.7 * b3.w + 0.5 * b4.w));        // (all of it, just torn open)
                glow = lerp(glow, lerp(molten, IN.col.a, _Loose), side);
            }

            // the slopes of craters and cracks the mesh is too coarse for, coming in with distance
            float far = max(_Slope, saturate((pixel - 6) / 60)) * hasMap * (1 - 0.85 * _Heat);
            float2 s = (m.ba - 0.5) * 2 * 1.4 * far;
            // (a wide face curves away: the map's axes carried round with it)
            float3 turn = (d + _MapC.xyz) * (_MapWide / max(1 + cosine, 0.3));
            float3 slope = (_MapU.xyz - turn * dot(_MapU.xyz, d)) * s.x + (_MapV.xyz - turn * dot(_MapV.xyz, d)) * s.y + bumps;
            slope = normalize(mul(slope, (float3x3)_ToPlanet) + 1e-9) * length(slope);
            slope -= wn * dot(slope, wn) * side;
            float3 n = normalize(wn - slope);
            o.Normal = normalize(float3(dot(WorldNormalVector(IN, float3(1, 0, 0)), n), dot(WorldNormalVector(IN, float3(0, 1, 0)), n), max(dot(wn, n), 0.02)));

            float rock = 1 + _Detail * (0.7 * big + 0.8 * mid + 0.9 * small + 0.9 * fine + 0.8 * grit + 0.8 * sand);
            // burnt: its own colours, faded and darkened (none so pale that it's not scorched)
            float light = dot(own, float3(0.30, 0.59, 0.11));
            own = lerp(light, own, 0.85) * 0.56;
            own *= min(1, 0.40 / max(max(own.r, max(own.g, own.b)), 1e-3)) / 0.30;
            float3 tint = lerp(_LandTint.rgb, _SeaTint.rgb, IN.col.b * face);
            tint = lerp(tint, lerp(own, own * _SeaTint.rgb, 0.6 * IN.col.b), _HasOwn * (1 - 0.8 * _Heat));
            tint = lerp(tint, lerp(_SideTint.rgb, float3(1.75, 2.05, 2.30), ice), side);
            o.Albedo = max(grey, 0.02) * rock * tint * (1 - 0.7 * saturate(glow));
            float flicker = 0.88 + 0.12 * sin(_Time.y * 0.9 + noise(p * 0.0004) * 12.0);
            float crust = saturate(1 + 1.2 * (mid + small + fine));       // (cooler, darker skin on the molten rock)
            o.Emission = _Glow.rgb * glow * glow * _GlowPower * flicker * crust + float3(1, 0.72, 0.40) * side * (1 - _Loose) * _Heat * _Heat * glow * glow * 0.35;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
