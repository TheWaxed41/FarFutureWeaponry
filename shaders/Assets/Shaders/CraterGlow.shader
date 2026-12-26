Shader "FarFutureWeaponry/CraterGlow"
{
    // Far Future Weaponry: the molten rock in a fresh crater, drawn over the terrain's own meshes, so it lies exactly on the
    // ground. Pools on its floor and cracks up its walls, cooling: white-yellow to orange to a dull red, the crust closing over
    // them. Everything's from where it is in the crater, so it stays put. Additive.
    Properties
    {
        _Centre ("Its middle (world)", Vector) = (0, 0, 0, 0)
        _U ("One way across it (world), over its radius", Vector) = (1, 0, 0, 0)
        _V ("The other", Vector) = (0, 0, 1, 0)
        _Radius ("Its radius (m)", Float) = 1000
        _Molten ("How molten (1 fresh, 0 cold)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Noise.cginc"
            float4 _Centre, _U, _V;
            float _Radius, _Molten, _Levels;
            float4 _Level[12];      // ground kept level: where (m from its middle), level to, all of it from
            struct v2f { float4 pos : SV_POSITION; float2 at : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                float3 w = mul(unity_ObjectToWorld, float4(vertex.xyz, 1)).xyz, to = _WorldSpaceCameraPos - w;
                o.at = float2(dot(w - _Centre.xyz, _U.xyz), dot(w - _Centre.xyz, _V.xyz));
                // (a little towards the camera: over the bumps Parallax raises on it close to)
                float far = length(to);
                w += to / max(far, 0.01) * min(1.2, far * 0.04);
                o.pos = mul(UNITY_MATRIX_VP, float4(w, 1));
                return o;
            }
            float layer(float2 p, float size, float pixel) { return (FfwNoise(float3(p / size, 3.7)) - 0.5) * saturate(2 - 5 * pixel / size); }
            float4 frag(v2f i) : SV_Target
            {
                float r = length(i.at);
                if (r > 1.25) discard;
                float2 m = i.at * _Radius;
                float pixel = max(length(ddx(m)), length(ddy(m)));
                float dug = 1;
                for (int k = 0; k < 12; k++) if (k < _Levels) dug *= smoothstep(_Level[k].z, _Level[k].w, length(m - _Level[k].xy));
                if (dug <= 0.004) discard;
                float R = _Radius;
                float big = layer(m, R * 0.23, pixel) + 0.5 * layer(m + 7, R * 0.09, pixel), mid = layer(m + 31, 60, pixel), small = layer(m + 5, 13, pixel), fine = layer(m + 2, 3, pixel) + 0.6 * layer(m + 9, 0.8, pixel);
                // pools where the floor's lowest; the crust grows in from their edges as they cool
                float pool = smoothstep(-0.10, 0.22, 0.62 - r + 1.1 * big + 0.30 * mid + 0.12 * small - 0.75 * (1 - _Molten));
                // cracks, thinner and fewer as it cools
                float wide = 0.012 + 0.030 * _Molten;
                float vein = max(smoothstep(wide, 0, abs(big + 0.35 * mid)), max(0.8 * smoothstep(wide * 1.6, 0, abs(mid + 0.4 * small)), 0.6 * smoothstep(wide * 2.2, 0, abs(small + 0.4 * fine))));
                vein *= smoothstep(1.2, 0.35, r) * saturate(0.25 + _Molten);
                float crust = saturate(0.62 + 1.1 * small + 1.2 * fine + 0.5 * _Molten);
                float heat = saturate(max(pool * crust, vein)) * (0.25 + 0.75 * _Molten) * smoothstep(0, 0.06, _Molten) * dug;
                float flicker = 0.93 + 0.07 * sin(_Time.y * 1.3 + big * 40);
                float3 col = float3(1, 0.16, 0.02) * heat + float3(1, 0.62, 0.12) * heat * heat * 1.3 + float3(1, 0.9, 0.7) * pow(heat, 5) * 1.2;
                return float4(col * 1.5 * flicker, 1);
            }
            ENDCG
        }
    }
}
