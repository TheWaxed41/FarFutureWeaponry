Shader "FarFutureWeaponry/ChunkGround"
{
    // Far Future Weaponry: the ground the KSC's buildings (and other mods' bases) stand on, once Kerbin's a fragment. Its
    // roads and tarmac are its own, dusted with ash; where it had grass it's the fragment's ground, the very same as the terrain
    // round it (ChunkRock.cginc). The tarmac's names are those of KSP's own ground shader, so its materials' settings carry over.
    Properties
    {
        _TarmacTexture ("Tarmac", 2D) = "gray" {}
        _TarmacColor ("Tarmac colour", Color) = (1, 1, 1, 1)
        _BlendMaskTexture ("Where it's tarmac (r)", 2D) = "black" {}
        _BlendMaskUsesUV0 ("That laid out as the tarmac is", Float) = 0
        _AllGround ("No tarmac: all of it was grass", Float) = 0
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
        _Loose ("A loose rock (no layers, nor core)", Float) = 0
        _Heat ("Just broken off: its sides glowing, its face not yet weathered", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma surface surf Lambert vertex:vert fullforwardshadows
        #pragma target 3.0
        #include "ChunkRock.cginc"
        sampler2D _TarmacTexture, _BlendMaskTexture;
        float4 _TarmacTexture_ST, _BlendMaskTexture_ST, _TarmacColor;
        float _BlendMaskUsesUV0, _AllGround;
        struct Input { float4 at; float3 worldPos; float3 worldNormal; INTERNAL_DATA };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float2 mask = _BlendMaskUsesUV0 > 0.5 ? v.texcoord.xy : v.texcoord1.xy;
            o.at = float4(v.texcoord.xy * _TarmacTexture_ST.xy + _TarmacTexture_ST.zw, mask * _BlendMaskTexture_ST.xy + _BlendMaskTexture_ST.zw);
            float3 other = abs(v.normal.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0);
            v.tangent = float4(normalize(cross(v.normal, other)), 1);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            float3 n, wn = WorldNormalVector(IN, float3(0, 0, 1)), ground, hot;
            Ground(IN.worldPos, wn, float4(0.30, 1, 0, 0), ground, n, hot);
            // (the mask's a little over nothing on much of the grass: pale tarmac showed through the dark ground there)
            float road = smoothstep(0.30, 0.70, tex2D(_BlendMaskTexture, IN.at.zw).r) * _TarmacColor.a * (1 - _AllGround);
            float3 tarmac = tex2D(_TarmacTexture, IN.at.xy).rgb * _TarmacColor.rgb;
            // (soot and dust blown over it)
            float3 q = mul((float3x3)_FineTurn, IN.worldPos) + _FineAt.xyz;
            float dust = saturate(0.30 + 0.9 * (noise(q / 8) - 0.5) + 0.5 * (noise(q / 2) - 0.5));
            tarmac = lerp(tarmac * 0.82, ground, 0.45 * dust);
            o.Albedo = lerp(ground, tarmac, road);
            o.Emission = hot * (1 - road);
            o.Normal = FFW_TANGENT(IN, normalize(lerp(n, wn, road)));
        }
        ENDCG
    }
    Fallback "Diffuse"
}
