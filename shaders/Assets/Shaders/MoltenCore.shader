Shader "FarFutureWeaponry/MoltenCore"
{
    // Far Future Weaponry: a gas giant's core, laid bare: molten, with dark plates of crust adrift on it. On a sphere of
    // radius 1, its surface. Second pass: the glow round it.
    Properties
    {
        _Noise ("Noise", 3D) = "" {}
        _Sun ("Sunlight", Vector) = (0, 1, 0, 0)
        _Heat ("Just laid bare", Float) = 0
        _Life ("Seconds", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "IgnoreProjector"="True" }
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Gas.cginc"
        float4 _Sun;
        float _Heat, _Life;
        struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
        v2f vert(float4 vertex : POSITION) { v2f o; o.pos = UnityObjectToClipPos(vertex); o.dir = vertex.xyz; return o; }
        v2f vertHalo(float4 vertex : POSITION) { v2f o; o.dir = vertex.xyz * 1.6; o.pos = UnityObjectToClipPos(float4(o.dir, 1)); return o; }
        float3 Eye() { return mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz; }
        ENDCG
        Pass
        {
            ZWrite On
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir), v = normalize(Eye() - i.dir);
                float t = _Life * 0.0015;
                float3 w = GasNoise(d + float3(0, t, 0), 5).rgb - 0.5;
                float4 big = GasNoise(d + w * 0.22 + t, 9), mid = GasNoise(d + w * 0.12 - t, 24), fine = GasNoise(d + w * 0.05, 90), tiny = GasNoise(d, 330);
                // crust where it has cooled, split by glowing seams
                float crust = smoothstep(0.34, 0.52, big.r * 0.7 + mid.g * 0.3 - 0.35 * _Heat);
                float seam = pow(big.a, 3) * 1.1 + pow(mid.a, 4) * 0.7 + pow(fine.a, 5) * 0.35;
                float heat = lerp(0.55 + 0.45 * mid.r, 0.05 + 0.65 * seam, crust) * (0.8 + 0.4 * fine.r) * (0.85 + 0.3 * tiny.r);
                heat += 0.6 * saturate(_Pixel * 8);        // (far off, a spark: its seams too fine to see)
                float3 col = GasHot(heat * (1 + 0.8 * _Heat)) * 0.9;
                float rock = 0.10 + 0.16 * fine.g + 0.10 * tiny.g;
                col += rock * float3(1.0, 0.88, 0.78) * crust * saturate(dot(d, _Sun.xyz)) * 0.8;
                col += float3(1.0, 0.45, 0.12) * pow(1 - saturate(dot(d, v)), 3) * 0.55;
                return float4(col, 1);
            }
            ENDCG
        }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Front
            CGPROGRAM
            #pragma vertex vertHalo
            #pragma fragment frag
            #pragma target 3.5
            float4 frag(v2f i) : SV_Target
            {
                float3 eye = Eye(), ray = normalize(i.dir - eye), q = eye - ray * dot(eye, ray);
                float off = length(q) - 1;
                clip(off);
                float glow = (0.55 * exp(-max(off, 0) / 0.05) + 0.30 * exp(-max(off, 0) / 0.18)) * smoothstep(0.58, 0.30, off) * (1 + _Heat);
                return float4(float3(1.0, 0.42, 0.10) * glow, 0);
            }
            ENDCG
        }
    }
    Fallback Off
}
