Shader "FarFutureWeaponry/ChunkTerrain"
{
    // Far Future Weaponry: what's left of Kerbin, its terrain close up and its scaled body far off alike.
    // The KSC face's look comes from a map made by the plugin (ChunkField.Bake): brightness (r), molten cracks (g), and
    // the slope of its craters and cracks (b, a), looked up per pixel, so it's the same however coarse the terrain's
    // mesh is there. Vertex colours: brightness (r), on the KSC face (g), darkened where its edge crumbles (b), molten (a).
    // Rock grain is noise in the planet's own frame at several sizes, each fading out before it's finer than a pixel.
    Properties
    {
        _Map ("Map of the KSC face", 2D) = "grey" {}
        _HasMap ("Map ready", Float) = 0
        _MapScale ("Map: 1 / (2 x its reach)", Float) = 0.6
        _Slope ("Slopes drawn at any distance (scaled body)", Float) = 0
        _Glow ("Molten colour", Color) = (1, 0.40, 0.07, 1)
        _GlowPower ("Glow", Float) = 3
        _Detail ("Detail strength", Float) = 0.30
        _PlanetOpacity ("Opacity (KSP sets it; unused)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface surf Lambert vertex:vert fullforwardshadows
        #pragma target 3.0
        sampler2D _Map;
        float4x4 _ToPlanet;     // world to the planet's own frame (m from its centre)
        float4 _MapU, _MapV, _MapC;
        float4 _Glow;
        float _GlowPower, _Detail, _HasMap, _MapScale, _Slope;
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
        // noise of this size (m), centred on 0, gone where a pixel covers more than about half of it
        float grain(float3 p, float size, float pixel)
        {
            float seen = saturate(2 - 4 * pixel / size);
            return seen > 0 ? (noise(p / size) - 0.5) * seen : 0;
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            float3 p = mul(_ToPlanet, float4(IN.worldPos, 1)).xyz;
            float3 dx = ddx(p), dy = ddy(p);
            float pixel = max(length(dx), length(dy));
            float3 d = normalize(p);
            float grey = IN.col.r, glow = IN.col.a;
            float3 wn = WorldNormalVector(IN, float3(0, 0, 1));

            float big = grain(p, 2300, pixel), mid = grain(p, 420, pixel), small = grain(p, 95, pixel), fine = grain(p, 21, pixel), grit = grain(p, 5, pixel);
            // (finer than the planet's own frame can hold: world space, which nobody can track at this size)
            float sand = grain(IN.worldPos, 0.7, pixel);

            float up = max(dot(d, _MapC.xyz), 0.35);
            float2 uv = float2(dot(d, _MapU.xyz), dot(d, _MapV.xyz)) / up * _MapScale + 0.5;
            float4 m = tex2D(_Map, uv);
            float face = saturate(IN.col.g * 2 - 0.5) * _HasMap;
            float texel = 0.0002442 * 6.0e5 / max(_MapScale, 0.1);      // (about a texel, in m)
            // close up the map's cracks are given a sharp, jagged edge
            float near = saturate(1.5 - pixel / (texel * 0.25));
            float sharp = smoothstep(0.30, 0.55, m.g + 0.5 * (small + 0.7 * fine));
            float crack = lerp(m.g, sharp * (0.45 + 0.55 * m.g), near);
            grey = lerp(grey, m.r * 0.6 - 0.13 * IN.col.b, face);
            glow = lerp(glow, crack, face);

            // the slopes of craters and cracks the mesh is too coarse for, coming in with distance
            float far = max(_Slope, saturate((pixel - 6) / 60)) * face;
            float2 s = (m.ba - 0.5) * 2 * 1.4 * far;
            float3 slope = _MapU.xyz * s.x + _MapV.xyz * s.y;
            slope = normalize(mul(slope, (float3x3)_ToPlanet) + 1e-9) * length(slope);
            float3 n = normalize(wn - slope);
            o.Normal = normalize(float3(dot(WorldNormalVector(IN, float3(1, 0, 0)), n), dot(WorldNormalVector(IN, float3(0, 1, 0)), n), max(dot(wn, n), 0.02)));

            float rock = 1 + _Detail * (0.7 * big + 0.8 * mid + 0.9 * small + 0.9 * fine + 0.8 * grit + 0.8 * sand);
            o.Albedo = max(grey, 0.02) * rock * float3(1, 0.98, 0.95) * (1 - 0.7 * saturate(glow));
            float flicker = 0.88 + 0.12 * sin(_Time.y * 0.9 + noise(p * 0.0004) * 12.0);
            float crust = saturate(1 + 1.2 * (mid + small + fine));       // (cooler, darker skin on the molten rock)
            o.Emission = _Glow.rgb * glow * glow * _GlowPower * flicker * crust;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
