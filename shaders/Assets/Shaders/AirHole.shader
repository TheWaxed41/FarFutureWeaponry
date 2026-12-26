Shader "FarFutureWeaponry/AirHole"
{
    // Far Future Weaponry: a planet's air pushed aside round the superlaser's beam. It knows nothing of whose air it is:
    // AirHoleTake (or AirHoleTakeNear), drawn just before atmospheres and clouds, keeps the picture without them; this,
    // drawn after them over the whole screen, puts that picture back by as much of the air in front of each pixel as is missing.
    // Along each line of sight it adds up the air there would be, and what's left of it round the hole: so from inside it the
    // sky's still there at its sides, the ground's as clear as the sky over it, and as it fills again all of it hazes over alike.
    // Everything's in the body's frame (its radii), y up at the hole's middle.
    Properties
    {
        _Hole ("Hole's radius (rad)", Float) = 0
        _Open ("How empty it is", Float) = 1
        _Soft ("How soft its edge is (of its radius)", Float) = 0.2
        _Top ("Top of the air", Float) = 1.12
        _Floor ("The ground, at its lowest", Float) = 1
        _Height ("The air's scale height", Float) = 0.01
        _HasDepth ("The camera keeps a depth picture, and the planet's drawn at its own size", Float) = 0
        _Near ("In the ship's own camera, the planet far off", Float) = 0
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
            ZTest Always
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _FFWBareGround, _FFWBareNear, _CameraDepthTexture;
            float _Hole, _Open, _Soft, _Top, _Floor, _Height, _HasDepth, _Near, _Seed, _Life, _Rim;
            float4 _Sun;
            struct v2f { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; float4 grab : TEXCOORD1; float4 scr : TEXCOORD2; };
            // (a small box round the camera: all of the screen, whichever way it looks)
            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.ray = vertex.xyz;
                o.pos = mul(UNITY_MATRIX_P, float4(mul((float3x3)UNITY_MATRIX_V, vertex.xyz * _ProjectionParams.y * 4), 1));
                o.grab = ComputeGrabScreenPos(o.pos); o.scr = ComputeScreenPos(o.pos);
                return o;
            }
            float hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float noise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            // The air here: how much (x), what's left of it (y), and how much of it is the hole's edge (z).
            float3 Air(float3 p)
            {
                float far = length(p); float3 d = p / far;
                float much = exp(-max(far - 1, 0) / _Height);
                float a = acos(clamp(d.y, -1, 1)), size = min(_Hole, 0.5), wide = _Soft * size + 1e-4;
                float off = (a - _Hole) / size, billow = 0;
                // billows round its edge
                if (abs(off) < 0.5 + _Soft * 2)
                {
                    float3 q = d * (4.5 / max(size, 0.02)) + _Seed + float3(0, _Life * 0.1, 0);
                    billow = noise(q) * 0.65 + noise(q * 2.3 + 7) * 0.35 - 0.5;
                }
                float edge = _Hole + 0.30 * size * billow;
                float empty = smoothstep(edge + wide * 0.5, edge - wide, a) * _Open;
                float rim = (a - edge) / (0.13 * size + 1e-4);
                return much * float3(1, 1 - empty, exp(-rim * rim) * (0.7 + 0.6 * billow));
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 world = normalize(i.ray), eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz, ray = mul((float3x3)unity_WorldToObject, world);
                float unit = length(ray); ray /= unit;
                // where the line of sight is in the air: from its top (or the eye), to its top again, the ground or whatever's seen
                float b = dot(eye, ray); float3 mid = eye - ray * b; float m2 = dot(mid, mid);
                float in2 = _Top * _Top - m2;
                if (in2 <= 0) discard;
                float half_ = sqrt(in2), from = max(0, -b - half_), to = -b + half_;
                float down2 = _Floor * _Floor - m2;
                if (down2 > 0) { float ground = -b - sqrt(down2); if (ground > 0) to = min(to, ground); }
                if (_HasDepth > 0.5)
                {
                    float z = tex2Dproj(_CameraDepthTexture, i.scr).r;
                    if (Linear01Depth(z) < 0.999) to = min(to, LinearEyeDepth(z) / max(dot(world, -UNITY_MATRIX_V[2].xyz), 0.05) * unit);
                }
                if (to <= from) discard;
                // either way from where the air's thickest, in steps longer and longer
                float thick = clamp(-b, from, to);
                float3 sum = 0;
                const float N = 22;
                float jitter = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715))));
                [loop] for (float k = 0; k < N; k++)
                {
                    float u = (k + jitter) / N, s = 2 * (k + 0.5) / (N * N);
                    sum += Air(eye + ray * lerp(thick, to, u * u)) * (to - thick) * s;
                    sum += Air(eye + ray * lerp(thick, from, u * u)) * (thick - from) * s;
                }
                // how much each hides (straight up, all the air there is hides about a fifth)
                sum *= 0.22 / _Height;
                float gone = saturate(1 - (1 - exp(-sum.y)) / max(1 - exp(-sum.x), 1e-5));
                float3 bare = _Near > 0.5 ? tex2Dproj(_FFWBareNear, i.grab).rgb : tex2Dproj(_FFWBareGround, i.grab).rgb;
                // the air pushed up at its edge: a slight white band, sunlit
                float white = _Rim * _Open * (1 - exp(-3 * sum.z)) * saturate(dot(normalize(eye + ray * thick), _Sun.xyz) * 1.5 + 0.15);
                float all = 1 - (1 - gone) * (1 - white);
                return float4((bare * gone * (1 - white) + float3(0.95, 0.98, 1.0) * white) / max(all, 1e-4), all);
            }
            ENDCG
        }
    }
    Fallback Off
}
