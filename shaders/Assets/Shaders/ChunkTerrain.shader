Shader "FarFutureWeaponry/ChunkTerrain"
{
    // Far Future Weaponry: the terrain of what's left of Kerbin. Lit rock in the vertex colour (grey and black, from the
    // plugin's terrain mod), and molten cracks glowing in the vertex alpha (0: none, 1: the hottest), seen by night too,
    // flickering a little. A little fine detail from a world-space noise so close up it's not just flat shading.
    Properties
    {
        _Glow ("Molten colour", Color) = (1, 0.40, 0.07, 1)
        _GlowPower ("Glow", Float) = 3
        _Detail ("Detail strength", Float) = 0.18
        _PlanetOpacity ("Opacity (KSP sets it; unused)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface surf Lambert vertex:vert fullforwardshadows
        #pragma target 3.0
        float4 _Glow;
        float _GlowPower, _Detail;
        struct Input { float4 col; float3 worldPos; };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.col = v.color;
        }

        float hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float noise(float3 x)
        {
            float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
            return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            // (world space moves with the floating origin: fine for grit a few metres across, which nobody can track)
            float3 p = IN.worldPos;
            float grit = noise(p * 0.35) * 0.6 + noise(p * 1.7) * 0.4;
            float g = IN.col.a;
            o.Albedo = IN.col.rgb * (1 - _Detail * 0.5 + _Detail * grit) * (1 - 0.7 * g);
            float flicker = 0.85 + 0.15 * sin(_Time.y * 0.9 + noise(p * 0.002) * 12.0);
            o.Emission = _Glow.rgb * g * g * _GlowPower * flicker;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
