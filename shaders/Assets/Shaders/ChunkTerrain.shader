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
        _SeaTint ("Its old sea beds'", Color) = (0.68, 0.68, 0.69, 1)
        _SideTint ("Its bare rock's: broken sides and loose rocks", Color) = (1, 0.98, 0.95, 1)
        _Unit ("How small its planet is (Kerbin: 1; half as big: 2)", Float) = 1
        _Ice ("Ice in its layers", Float) = 0
        _Own ("Its planet's own colours, laid out by longitude and latitude", 2D) = "grey" {}
        _HasOwn ("It has them", Float) = 0
        _OwnOnto ("Longitude to u (times, plus), latitude to v", Vector) = (1, 0.5, 1, 0.5)
        _Scorched ("It has craters: the vertices' alpha is how burnt it is", Float) = 0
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
        #include "ChunkRock.cginc"
        struct Input { float4 col; float3 worldPos; float3 worldNormal; INTERNAL_DATA };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.col = v.color;
            float3 other = abs(v.normal.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0);
            v.tangent = float4(normalize(cross(v.normal, other)), 1);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            float3 n;
            Ground(IN.worldPos, WorldNormalVector(IN, float3(0, 0, 1)), IN.col, o.Albedo, n, o.Emission);
            o.Normal = FFW_TANGENT(IN, n);
        }
        ENDCG
    }
    Fallback "Diffuse"
}
