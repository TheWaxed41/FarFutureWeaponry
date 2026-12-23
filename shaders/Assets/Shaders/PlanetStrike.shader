Shader "FarFutureWeaponry/PlanetStrike"
{
    // Far Future Weaponry: a planet's surface as the superlaser strikes it, on a shell just over its ground in scaled
    // space. Darkness spreading from the strike, and behind it glowing cracks in the crust, their fronts ragged. Worked
    // out per pixel from how far it is round from the strike. One pass: darkens and glows (premultiplied).
    // In the last seconds the lines it's about to break along open (_Split), white light in the gaps between its pieces.
    // Once it's broken, each piece keeps its own share of the skin (_Piece), cooling (_Cool).
    Properties
    {
        _Cracks ("Crackle: big (r), small (g), noise (b)", 2D) = "black" {}
        _Hit ("Strike (body's frame)", Vector) = (0, 1, 0, 0)
        _Dark ("Darkness reaches (rad)", Float) = 0
        _Glow ("Glow reaches (rad)", Float) = 0
        _Bright ("Brightness", Float) = 1
        _Edges ("How far inside each piece's face (r, g, b; radii), laid out by longitude and latitude", 2D) = "black" {}
        _HasEdges ("Edges known", Float) = 0
        _Split ("The gaps open", Float) = 0
        _Piece ("Only this piece's (rgb: which; a: 1)", Vector) = (0, 0, 0, 0)
        _Cool ("Cooled", Float) = 0
        _Sun ("Sunlight (body's frame)", Vector) = (0, 1, 0, 0)
        _Bare ("No air over it, this far round (rad)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        // With its air gone, the ground's in plain sunlight: brighter (times what's there; the haze did that before).
        Pass
        {
            Blend DstColor One
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _Hit, _Sun;
            float _Bare;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION) { v2f o; o.pos = UnityObjectToClipPos(vertex); o.dir = vertex.xyz; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float a = acos(clamp(dot(d, _Hit.xyz), -1, 1));
                float gain = 0.7 * smoothstep(0, 0.25, _Bare - a) * smoothstep(0, 0.35, dot(d, _Sun.xyz));
                return float4(gain, gain, gain, 0);
            }
            ENDCG
        }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Noise.cginc"
            sampler2D _Cracks, _Edges;
            float4 _Hit, _Piece, _Sun;
            float4x4 _ToField;      // the body's frame to its terrain's (the edges')
            float _Dark, _Glow, _Bright, _HasEdges, _Split, _Cool;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION) { v2f o; o.pos = UnityObjectToClipPos(vertex); o.dir = vertex.xyz; return o; }

            // Soot and slag: soft, uneven blotches with finer ones in them, turned from size to size so that no grid shows.
            float Burnt(float3 p)
            {
                float a = 0.5, s = 0; p = float3(0.36 * p.x + 0.48 * p.y - 0.80 * p.z, -0.80 * p.x + 0.60 * p.y, 0.48 * p.x + 0.64 * p.y + 0.60 * p.z) * 6.5;
                for (int k = 0; k < 6; k++) { s += a * FfwNoise(p); a *= 0.56; p = float3(0.36 * p.x + 0.48 * p.y - 0.80 * p.z, -0.80 * p.x + 0.60 * p.y, 0.48 * p.x + 0.64 * p.y + 0.60 * p.z) * 2.17 + 11.3; }
                return saturate((s - 0.28) / 0.62);
            }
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
                float soot = Burnt(d), ragged = a + (soot - 0.5) * 0.30;
                float dark = saturate((_Dark - ragged) / 0.30);
                float lit = saturate((_Glow - ragged) / 0.30);
                float close = exp(-a / 0.5), front = lit * exp(-max(_Glow - ragged, 0) / 0.22);
                // wide cracks first, finer ones filling in behind the front
                float web = max(c.r, max(c.g * 0.6, f.g * 0.5) * saturate((_Glow - ragged - 0.12) / 0.5));
                web = saturate((web - 0.5 * _Cool) / (1 - 0.5 * _Cool));        // (cooling: from the cracks' sides in)
                float heat = web * (0.75 + 0.9 * close + 0.9 * front) + 0.13 * lit * soot * exp(-max(_Glow - ragged, 0) / 0.35) + 0.35 * close * close;
                heat *= pow(saturate(1 - _Cool), 1.3);
                float3 col = float3(1.0, 0.36, 0.06) * heat + float3(1.0, 0.75, 0.35) * pow(saturate(heat), 3) * 0.8;
                float4 skin = float4(col * lit * _Bright, dark * (0.95 - 0.07 * soot) * (1 - _Cool));
                // the burnt crust: charcoal, a little brighter than the sky behind it even at night
                float sun = pow(saturate(dot(d, _Sun.xyz)), 0.75);
                skin.rgb += float3(0.135, 0.118, 0.106) * (0.45 + 0.95 * soot * soot) * (0.22 + 0.78 * sun) * skin.a;

                float3 q = mul((float3x3)_ToField, d);
                float3 e = tex2Dlod(_Edges, float4(atan2(q.z, q.x) * 0.15915494 + 0.5, asin(clamp(q.y, -1, 1)) * 0.31830989 + 0.5, 0, 0)).rgb;
                float one = _Piece.w > 0.5 ? dot(e, _Piece.xyz) : max(e.r, max(e.g, e.b));
                float pixel = max(fwidth(one), 1e-4);
                if (_HasEdges < 0.5) return skin;
                float on = saturate(one / pixel + 0.5);         // (on a piece's face)
                float rim = exp(-max(one, 0) / 0.016) * (_Piece.w > 0.5 ? 1 - _Cool : _Split);
                skin.rgb += float3(1, 0.60, 0.22) * rim * rim * 0.9;
                // their light on the ground beside them: white close by, warmer and fainter further off
                float glow = _Piece.w > 0.5 ? pow(saturate(1 - _Cool), 20) : _Split;
                float beside = max(one, 0);
                skin.rgb += (float3(1, 0.86, 0.62) * exp(-beside / 0.03) * 0.75 + float3(1, 0.52, 0.20) * exp(-beside / 0.11) * 0.5) * glow;
                if (_Piece.w > 0.5) return skin * on;
                // the gaps: from their edges in, till all that isn't a piece's face is light
                float reach = _Split * (0.25 + 0.75 * _Split) * 0.64;
                float gap = (1 - on) * saturate((reach * (0.75 + 0.5 * soot) + one) / 0.02) * saturate(_Split * 20);
                return float4(lerp(skin.rgb, float3(1.5, 1.32, 1.05), gap), max(skin.a, gap));
            }
            ENDCG
        }
    }
    Fallback Off
}
