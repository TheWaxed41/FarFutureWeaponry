Shader "FarFutureWeaponry/AirShell"
{
    // Far Future Weaponry: a destroyed planet's air, blown off it: a glowing shell that starts where the atmosphere was,
    // swells and thins away. The hole the beam had pushed in it is still there. Marched through, front and back.
    // On a sphere round the planet's middle, a unit its radius, its axes the world's.
    Properties
    {
        _Air ("The air's colour", Color) = (0.45, 0.65, 1, 1)
        _HotColor ("Heated air's", Color) = (1, 0.62, 0.30, 1)
        _Hot ("How hot", Float) = 0
        _Inner ("Its underside (radii)", Float) = 1
        _Top ("Its top (radii)", Float) = 1.07
        _Dense ("How thick", Float) = 2.6
        _Fade ("How much is left", Float) = 1
        _Solid ("The planet still hides what's behind it", Float) = 1
        _Hit ("Where the beam struck", Vector) = (0, 1, 0, 0)
        _Hole ("Hole's radius (rad; 0: none)", Float) = 0
        _Sun ("Towards the Sun", Vector) = (0, 1, 0, 0)
        _Life ("Seconds", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _Air, _HotColor, _Hit, _Sun;
            float _Hot, _Inner, _Top, _Dense, _Fade, _Solid, _Hole, _Life;
            struct v2f { float4 pos : SV_POSITION; float3 p : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION)
            { v2f o; float4 v = float4(vertex.xyz * _Top * 1.02, 1); o.pos = UnityObjectToClipPos(v); o.p = v.xyz; return o; }

            float hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float noise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            // light (rgb) and thickness (a) between these two distances from the ray's nearest point to the middle
            float4 through(float3 nigh, float3 dir, float a, float b)
            {
                float4 sum = 0;
                float dt = max(b - a, 0) / 8;
                for (int i = 0; i < 8; i++)
                {
                    float3 x = nigh + dir * (a + dt * (i + 0.5));
                    float r = length(x); float3 n = x / max(r, 1e-4);
                    float up = (r - _Inner) / (_Top - _Inner);
                    float billow = noise(n * 9 + _Life * 0.15);
                    // (the hole: its edge ragged, the air by it hotter)
                    float off = acos(clamp(dot(n, _Hit.xyz), -1, 1)) - _Hole - 0.07 * (billow - 0.5);
                    float open = _Hole > 0.001 ? smoothstep(-0.015, 0.05, off) : 1;
                    float d = exp(-3 * max(up, 0)) * smoothstep(-0.02, 0.02, up) * saturate((1 - up) * 5) * open * (0.65 + 0.7 * billow);
                    float day = saturate(dot(n, _Sun.xyz) * 1.5 + 0.35);
                    float hot = saturate(_Hot * (0.55 + 0.6 * billow) + (_Hole > 0.001 ? 0.35 * exp(-max(off, 0) / 0.12) : 0));
                    sum += float4(lerp(_Air.rgb * (0.10 + 0.90 * day), _HotColor.rgb, hot) * d, d) * dt;
                }
                return sum;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz;
                float3 dir = normalize(i.p - eye);
                // (from the shell, not the eye: that can be far off, on the map)
                float3 nigh = i.p - dir * dot(i.p, dir);
                float b2 = dot(nigh, nigh), from = dot(eye - nigh, dir);
                float h2 = _Top * _Top - b2;
                if (h2 <= 0) return 0;
                float h = sqrt(h2), g = sqrt(max(_Inner * _Inner - b2, 0));
                float4 s = through(nigh, dir, max(-h, from), max(-g, from));
                float hidden = saturate((_Inner * _Inner - b2) / 0.01) * _Solid;       // (behind the planet)
                s += through(nigh, dir, max(g, from), max(h, from)) * (1 - hidden);
                float a = 1 - exp(-s.a * _Dense);
                float3 col = s.rgb / max(s.a, 1e-5);
                return float4(col * a, a * 0.35) * _Fade;
            }
            ENDCG
        }
    }
    Fallback Off
}
