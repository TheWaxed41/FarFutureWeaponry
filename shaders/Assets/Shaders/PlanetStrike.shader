Shader "FarFutureWeaponry/PlanetStrike"
{
    // Far Future Weaponry: a planet's surface as the superlaser strikes it, on a shell just over its ground in scaled
    // space. Darkness spreading from the strike, and behind it glowing cracks in the crust, their fronts ragged. Worked
    // out per pixel from how far it is round from the strike. One pass: darkens and glows (premultiplied).
    // In the last seconds the lines it's about to break along open (_Split), white light in the gaps between its pieces.
    // Struck by a bomb (_Crater), there's a molten crater, its depth worked out along the line of sight, and a front of fire.
    // Once it's broken, each piece keeps its own share of the skin (_Piece), cooling (_Cool).
    Properties
    {
        _Cracks ("Crackle: big (r), small (g), noise (b)", 2D) = "black" {}
        _Hit ("Strike (body's frame)", Vector) = (0, 1, 0, 0)
        _Dark ("Darkness reaches (rad)", Float) = 0
        _Glow ("Glow reaches (rad)", Float) = 0
        _Bright ("Brightness", Float) = 1
        _Edges ("How far inside each piece's face (r, g, b, a; radii), laid out by longitude and latitude", 2D) = "black" {}
        _HasEdges ("Edges known", Float) = 0
        _Split ("The gaps open", Float) = 0
        _Piece ("Which piece (r, g, b, a)", Vector) = (0, 0, 0, 0)
        _One ("Only that piece's", Float) = 0
        _Cool ("Cooled", Float) = 0
        _Sun ("Sunlight (body's frame)", Vector) = (0, 1, 0, 0)
        _Crater ("Bomb: its crater's radius (rad), depth (radii); its front (rad), how bright", Vector) = (0, 0, 0, 0)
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
            float4 _Hit, _Piece, _Sun, _Crater;
            float4x4 _ToField;      // the body's frame to its terrain's (the edges')
            float _Dark, _Glow, _Bright, _HasEdges, _Split, _Cool, _One;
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

            // How far under the old ground the crater is, this share of the way out to its edge: a flat floor, steep walls.
            float Dug(float q) { float w = saturate(1 - q * q); return _Crater.y * (0.35 * w + 0.65 * smoothstep(0.06, 0.62, w)); }

            // The crater (d: where the line of sight meets the old ground; edge: its ragged edge here, rad): colour, and how much.
            float4 Crater(float3 d, float3 eye, float a, float ragged, float sun, float hot)
            {
                float R = _Crater.x * (1 + 0.32 * (ragged - 0.5));
                float over = a / max(R, 1e-3);
                if (over > 3.4) return 0;
                float3 x0 = abs(_Hit.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0), ax = normalize(cross(_Hit.xyz, x0)), ay = cross(_Hit.xyz, ax);
                float2 way = normalize(float2(dot(d, ax), dot(d, ay)) + 1e-5);
                if (over >= 1)
                {
                    // thrown out of it: rays of molten rock over the ground, and its lip, heaped up and scorched
                    float rays = FfwNoise(float3(way * 9, 3.1)) * 0.6 + FfwNoise(float3(way * 23, 7.7)) * 0.4, reach = 1.15 + 2.6 * pow(saturate(rays * 1.5 - 0.35), 2);
                    float on = smoothstep(reach, 1, over), bits = FfwFbm(float3(way * 16, over * 5));
                    float lip = exp(-pow((over - 1.04) / 0.09, 2));
                    float heat = (on * (0.25 + 1.1 * bits * bits) * exp(-(over - 1) / 0.7) + lip * (0.10 + 0.75 * bits * bits)) * hot;
                    float3 col = float3(1.0, 0.36, 0.06) * heat + float3(1.0, 0.75, 0.35) * pow(saturate(heat), 3) * 0.8 + float3(0.16, 0.13, 0.11) * lip * (0.15 + sun);
                    return float4(col, saturate(0.75 * lip + 0.5 * on));
                }
                // down in along the line of sight to its floor or its wall
                float3 ray = normalize(d - eye), x = d;
                float step_ = (2 * sin(R) + _Crater.y) / 22, s = 0, q = over;
                [loop] for (int k = 0; k < 22; k++) { s += step_; x = d + ray * s; q = acos(clamp(dot(normalize(x), _Hit.xyz), -1, 1)) / R; if (length(x) < 1 - Dug(q)) break; }
                [loop] for (int j = 0; j < 6; j++) { step_ *= 0.5; x = d + ray * s; q = acos(clamp(dot(normalize(x), _Hit.xyz), -1, 1)) / R; s += length(x) < 1 - Dug(q) ? -step_ : step_; }
                x = d + ray * s; q = saturate(acos(clamp(dot(normalize(x), _Hit.xyz), -1, 1)) / R);
                float2 at = float2(dot(x, ax), dot(x, ay)) / R, round_ = normalize(at + 1e-5);
                // its floor: a sea of melt, plates of dark crust adrift on it; its walls: terraces, melt running down them
                float melt = FfwFbm(float3(at * 3.2, 1.3)), plate = FfwFbm(float3(at * 7.5 + melt * 1.6, 4.4));
                float crust = smoothstep(0.42, 0.60, plate + 0.16 * q);
                float floor_ = lerp(1.15, 0.75, q) * (0.45 + 0.9 * melt) * (1 - 0.80 * crust);
                float runs = FfwNoise(float3(round_ * 15, q * 2.2)) * 0.6 + FfwNoise(float3(round_ * 41, q * 4)) * 0.4;
                float shelf = 0.5 + 0.5 * sin(q * 46 + melt * 7);
                float wall = 0.10 + 1.25 * pow(saturate(runs * 1.45 - 0.32), 2) + 0.18 * shelf;
                float up = smoothstep(0.60, 0.78, q), heat = lerp(floor_, wall, up) * hot;
                float3 rock = float3(0.17, 0.135, 0.11) * (0.35 + 0.65 * shelf) * (0.12 + 0.9 * sun) + float3(0.5, 0.16, 0.03) * 0.35 * hot * up * (1 - q * 0.6);
                float3 c = rock * lerp(crust, 1, up) + float3(1.0, 0.36, 0.06) * heat + float3(1.0, 0.75, 0.35) * pow(saturate(heat), 3) * 0.8 + float3(1, 0.9, 0.7) * pow(saturate(heat - 0.8), 2) * 0.7;
                return float4(c, 1);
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

                if (_Crater.x > 0)
                {
                    // the bomb's: its crater, and its front racing out over the ground
                    float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz;
                    float4 hole = Crater(d, eye, a, FfwFbm(d * 9 + 2.7), sun, pow(saturate(1 - _Cool), 1.1));
                    skin.rgb = lerp(skin.rgb, hole.rgb, hole.a); skin.a = max(skin.a, hole.a);
                    float past = _Crater.z - a + 0.10 * (soot - 0.5), wave = past > 0 ? exp(-past / 0.16) : exp(past / 0.018);
                    skin.rgb += (float3(1.0, 0.50, 0.16) * wave + float3(1.0, 0.92, 0.75) * wave * wave * wave) * _Crater.w * (0.6 + 0.8 * soot) * step(_Crater.x, a);
                }

                float3 q = mul((float3x3)_ToField, d);
                float4 e = tex2Dlod(_Edges, float4(atan2(q.z, q.x) * 0.15915494 + 0.5, asin(clamp(q.y, -1, 1)) * 0.31830989 + 0.5, 0, 0));
                float one = _One > 0.5 ? dot(e, _Piece) : max(max(e.r, e.g), max(e.b, e.a));
                float pixel = max(fwidth(one), 1e-4);
                if (_HasEdges < 0.5) return skin;
                float on = saturate(one / pixel + 0.5);         // (on a piece's face)
                float rim = exp(-max(one, 0) / 0.016) * (_One > 0.5 ? 1 - _Cool : _Split);
                skin.rgb += float3(1, 0.60, 0.22) * rim * rim * 0.9;
                // their light on the ground beside them: white close by, warmer and fainter further off
                float glow = _One > 0.5 ? pow(saturate(1 - _Cool), 20) : _Split;
                float beside = max(one, 0);
                skin.rgb += (float3(1, 0.86, 0.62) * exp(-beside / 0.03) * 0.75 + float3(1, 0.52, 0.20) * exp(-beside / 0.11) * 0.5) * glow;
                if (_One > 0.5) return skin * on;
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
