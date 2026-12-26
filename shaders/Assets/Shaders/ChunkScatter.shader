Shader "FarFutureWeaponry/ChunkScatter"
{
    // Far Future Weaponry: the rocks and burnt trees on a planet's pieces, drawn many at once. Rocks are the ground they lie on
    // (ChunkRock.cginc), on their own shape. Trees are charcoal: split along the grain and across it, ashy in places, embers still
    // glowing deep in some of the splits.
    Properties
    {
        _Tree ("A burnt tree", Float) = 0
        _Embers ("Embers", Float) = 1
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
        _SeaTint ("Its old sea beds'", Color) = (0.42, 0.42, 0.43, 1)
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
        #pragma surface surf Lambert vertex:vert fullforwardshadows addshadow
        #pragma multi_compile_instancing
        #pragma target 3.0
        #include "ChunkRock.cginc"
        float _Tree, _Embers;
        struct Input { float4 at; float3 worldPos; float3 worldNormal; INTERNAL_DATA };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            // (where on the tree, in metres, and a number of its own from its size)
            float big = length(float3(unity_ObjectToWorld[0][1], unity_ObjectToWorld[1][1], unity_ObjectToWorld[2][1]));
            o.at = float4(v.vertex.xyz * big, frac(big * 97.31));
            float3 other = abs(v.normal.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0);
            v.tangent = float4(normalize(cross(v.normal, other)), 1);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            float3 wn = WorldNormalVector(IN, float3(0, 0, 1)), n = wn;
            if (_Tree < 0.5)
            {
                float3 hot;
                Ground(IN.worldPos, wn, float4(0.30, 1, 0, 0), o.Albedo, n, hot);
                o.Albedo *= 0.85 + 0.45 * IN.at.w;
                o.Emission = 0;
            }
            else
            {
                float3 p = IN.at.xyz + IN.at.w * 50 + 100;
                float pixel = max(length(ddx(p)), length(ddy(p)));
                float near = saturate(2 - pixel / 0.02), mid = saturate(2 - pixel / 0.12);
                float along = noise(p * float3(9, 0.9, 9)), fine = noise(p * float3(34, 5, 34)), patch_ = noise(p * float3(0.9, 0.35, 0.9) + 9);
                // charcoal breaks into blocks: splits along the grain, others across it
                float split = max(smoothstep(0.10, 0.02, abs(along - 0.5)), 0.8 * smoothstep(0.08, 0.02, abs(noise(p * float3(3, 7, 3) + 31) - 0.5))) * mid;
                float ash = smoothstep(0.58, 0.80, patch_ + 0.18 * (fine - 0.5));
                float grey = 0.030 + 0.030 * along * mid + 0.030 * fine * near;
                grey = lerp(grey, 0.17 + 0.09 * fine, ash * 0.7) * (1 - 0.65 * split);
                o.Albedo = grey * float3(1.06, 1, 0.95);
                float ember = split * smoothstep(0.62, 0.80, noise(p * 0.55 + 70)) * (1 - ash) * saturate(1.4 - IN.at.y * 0.09);
                o.Emission = float3(1, 0.30, 0.05) * ember * _Embers * (0.8 + 0.5 * sin(_Time.y * 1.7 + IN.at.w * 40 + p.y));
                n = normalize(wn + (float3(along, fine, noise(p * float3(9, 0.9, 9) + 17)) - 0.5) * 0.5 * mid);
            }
            o.Normal = FFW_TANGENT(IN, n);
        }
        ENDCG
    }
    Fallback "Diffuse"
}
