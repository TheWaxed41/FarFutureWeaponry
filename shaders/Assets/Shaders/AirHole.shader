Shader "FarFutureWeaponry/AirHole"
{
    // Far Future Weaponry: a planet's air pushed aside round the superlaser's beam. It knows nothing of whose air it is:
    // AirHoleTake (or AirHoleTakeNear), drawn just before atmospheres and clouds, keeps the picture without them; this,
    // drawn after them, puts that picture back inside the hole.
    // On a round patch of sky at the top of the air, or all of it: y up at the hole's middle.
    Properties
    {
        _Hole ("Hole's radius (rad)", Float) = 0
        _Open ("How clear it is", Float) = 1
        _Near ("In the ship's own camera", Float) = 0
        _Rim ("White at its edge", Float) = 0
        _Sun ("Sunlight (its frame)", Vector) = (0, 1, 0, 0)
        _Seed ("Seed", Float) = 0
        _Life ("Seconds", Float) = 0
    }
    SubShader
    {
        LOD 200
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _FFWBareGround, _FFWBareNear;
            float _Hole, _Open, _Near, _Seed, _Life, _Rim;
            float4 _Sun;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; float4 grab : TEXCOORD1; };
            v2f vert(float4 vertex : POSITION)
            { v2f o; o.pos = UnityObjectToClipPos(vertex); o.dir = vertex.xyz; o.grab = ComputeGrabScreenPos(o.pos); return o; }
            float hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float noise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            float4 frag(v2f i) : SV_Target
            {
                // (the ship's own camera has no planet to hide what's behind it: nothing there on the far side)
                if (_Near > 0.5)
                {
                    float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz, to = i.dir - eye;
                    float along = -dot(eye, to) / dot(to, to);
                    if (along > 0 && along < 1 && length(eye + to * along) < 0.998) discard;
                }
                float3 d = normalize(i.dir);
                float a = acos(clamp(d.y, -1, 1));
                // billows round its edge, soft: the air thins away into it
                float3 q = d * 9 + _Seed + float3(0, _Life * 0.1, 0);
                float billow = noise(q) * 0.55 + noise(q * 2.3 + 7) * 0.30 + noise(q * 5.1 + 3) * 0.15 - 0.5;
                float size = min(_Hole, 0.5);
                float edge = _Hole + 0.30 * size * billow;
                float inside = smoothstep(edge, edge - 0.22 * size - 1e-4, a) * _Open;
                float3 bare = _Near > 0.5 ? tex2Dproj(_FFWBareNear, i.grab).rgb : tex2Dproj(_FFWBareGround, i.grab).rgb;
                // the air pushed up at its edge: a slight white band, sunlit
                float off = (a - edge) / (0.13 * size + 1e-4);
                float white = _Rim * _Open * exp(-off * off) * (0.7 + 0.6 * billow) * saturate(dot(d, _Sun.xyz) * 1.5 + 0.15);
                float all = 1 - (1 - inside) * (1 - white);
                return float4((bare * inside * (1 - white) + float3(0.95, 0.98, 1.0) * white) / max(all, 1e-4), all);
            }
            ENDCG
        }
    }
    Fallback Off
}
