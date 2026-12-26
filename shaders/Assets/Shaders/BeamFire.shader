Shader "FarFutureWeaponry/BeamFire"
{
    // Far Future Weaponry: the flames round a violent superlaser beam (the red and cracked crystals'), on a strip wider
    // than the beam that faces the camera. Its texture runs 0-1 across it, and times _Len in metres along it. Tongues of
    // fire tear off the beam's edges and stream the way it goes; the more of it is fire (_Fire), the further out they
    // reach and the hotter they burn, from the crystal's colour through yellow to white. Additive.
    Properties
    {
        _Tint ("Beam colour", Color) = (1, 0.45, 0.1, 1)
        _Fire ("How much of it is fire", Range(0, 1)) = 1
        _Wild ("How violent", Range(0, 1)) = 1
        _Len ("Metres a unit of texture along it", Float) = 1
        _Across ("Metres across it", Float) = 3
        _Level ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Noise.cginc"
            float4 _Tint;
            float _Fire, _Wild, _Len, _Across, _Level;
            float4 _CutA, _CutB;      // cut off along these (a mirror's face: see BeamLine)
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };
            v2f vert(float4 vertex : POSITION, float2 uv : TEXCOORD0) { v2f o; o.pos = UnityObjectToClipPos(vertex); o.uv = uv; o.world = mul(unity_ObjectToWorld, float4(vertex.xyz, 1)).xyz; return o; }
            float4 frag(v2f i) : SV_Target
            {
                clip(min(dot(i.world, _CutA.xyz) + _CutA.w, dot(i.world, _CutB.xyz) + _CutB.w));
                float across = max(_Across, 0.01);
                float v = (i.uv.y - 0.5) * 2;                    // -1..1 across it
                float r = abs(v);
                float u = i.uv.x * _Len / across;                // along it, in widths of the strip
                float t = _Time.y;
                float side = v > 0 ? 0 : 37.3;                   // (each edge burns its own way)
                // long tongues streaming along, licking outwards: big ones, with small ones torn off them
                float speed = 5 + 9 * _Wild;
                // (swept back the further out they are, and curling)
                float curl = (FfwNoise(float3(u * 1.3 - t * speed * 0.6, r * 2, side + 5 + t)) - 0.5) * 0.5;
                float big = FfwFbm(float3(u * 1.1 + r * 0.9 - t * speed * 0.55, r * 2.2 + curl - t * 1.3, side + t * 0.8));
                float small = FfwFbm(float3(u * 3.2 + r * 2.4 - t * speed, r * 8 + curl * 3 - t * 3.2, side + 11 + t * 1.7));
                // how far out they reach here, how solid they are this far out, and the gaps torn in them
                float reach = lerp(0.42, 0.95, _Fire) * (0.55 + 0.45 * _Wild);
                float tongue = saturate((big * 2.1 - 0.55)) * reach + 0.10;
                float body = saturate((tongue - r) / max(tongue, 0.05));
                float torn = smoothstep(0.30, 0.68, small + body * 0.42);
                float flame = smoothstep(0, 0.35, body) * torn;
                // the beam's own thin sheath, rippling
                float sheath = exp(-pow(r / 0.24, 2)) * (0.35 + 0.8 * small);
                // and whips of light across it now and then
                float whip = pow(saturate(1 - abs(v - (FfwNoise(float3(u * 1.1 - t * speed * 0.8, 3.7, t * 2.3)) - 0.5) * 2.2 * reach) / 0.05), 2)
                             * smoothstep(0.62, 0.8, FfwNoise(float3(u * 0.45 - t * speed * 0.5, 9.1, t * 1.9))) * _Wild;
                // hottest at the beam, cooling out to deep red at the tongues' tips
                float heat = saturate(body * body * 0.75 + (small - 0.45) * 0.7 * body + sheath * 0.25);
                float3 deep = _Tint.rgb * _Tint.rgb * float3(0.85, 0.35, 0.4);
                float3 hot = lerp(_Tint.rgb, float3(1, 0.80, 0.42), 0.12 + 0.6 * _Fire);
                float3 c = lerp(deep, _Tint.rgb, smoothstep(0.04, 0.42, heat));
                c = lerp(c, hot, smoothstep(0.5, 0.95, heat));
                float3 o = c * (flame * (0.28 + 0.75 * heat) * lerp(0.8, 1.15, _Fire) + sheath * 0.35) + hot * whip * 1.2;
                float edge = smoothstep(1.0, 0.82, r);           // (nothing at the strip's own edge)
                o *= edge * max(_Level, 0);
                return float4(max(o, 0), 0);
            }
            ENDCG
        }
    }
}
