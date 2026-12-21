Shader "FarFutureWeaponry/PlanetStrike"
{
    // Far Future Weaponry: a planet's surface as the superlaser strikes it, on a shell just over its ground in scaled
    // space. Darkness spreading from the strike, and behind it glowing cracks in the crust, their fronts ragged. Worked
    // out per pixel from how far it is round from the strike. One pass: darkens and glows (premultiplied).
    Properties
    {
        _Cracks ("Crackle: big (r), small (g), noise (b)", 2D) = "black" {}
        _Hit ("Strike (body's frame)", Vector) = (0, 1, 0, 0)
        _Dark ("Darkness reaches (rad)", Float) = 0
        _Glow ("Glow reaches (rad)", Float) = 0
        _Bright ("Brightness", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _Cracks;
            float4 _Hit;
            float _Dark, _Glow, _Bright;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION) { v2f o; o.pos = UnityObjectToClipPos(vertex); o.dir = vertex.xyz; return o; }

            float3 tri(float3 d, float scale)
            {
                float3 w = pow(abs(d), 12); w /= w.x + w.y + w.z;
                return tex2D(_Cracks, d.yz * scale).rgb * w.x + tex2D(_Cracks, d.zx * scale + 0.37).rgb * w.y + tex2D(_Cracks, d.xy * scale + 0.71).rgb * w.z;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float a = acos(clamp(dot(d, _Hit.xyz), -1, 1));
                float3 c = tri(d, 1.1), f = tri(d, 3.7);
                float ragged = a + (c.b - 0.5) * 0.30 + (f.b - 0.5) * 0.10;
                float dark = saturate((_Dark - ragged) / 0.30);
                float lit = saturate((_Glow - ragged) / 0.30);
                float close = exp(-a / 0.5), front = lit * exp(-max(_Glow - ragged, 0) / 0.22);
                // wide cracks first, finer ones filling in behind the front
                float web = max(c.r, max(c.g * 0.6, f.g * 0.5) * saturate((_Glow - ragged - 0.12) / 0.5));
                float heat = web * (0.75 + 0.9 * close + 0.9 * front) + 0.10 * lit * (0.6 + c.b) + 0.35 * close * close;
                float3 col = float3(1.0, 0.36, 0.06) * heat + float3(1.0, 0.75, 0.35) * pow(saturate(heat), 3) * 0.8;
                return float4(col * lit * _Bright, dark * (0.68 + 0.14 * c.b));
            }
            ENDCG
        }
    }
    Fallback Off
}
