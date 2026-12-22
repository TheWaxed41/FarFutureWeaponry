Shader "FarFutureWeaponry/AirHole"
{
    // Far Future Weaponry: a planet's air pushed aside round the superlaser's beam. It knows nothing of whose air it is:
    // AirHoleTake, drawn just before atmospheres and clouds, keeps the picture without them; this, drawn after them,
    // puts that picture back inside the hole, and draws the air heaped up round it.
    // On a round patch of sky at the top of the air: uv from -1 to 1 across it.
    Properties
    {
        _Hole ("Hole's radius (share of the patch)", Float) = 0
        _Band ("Heaped-up air's width (share of the patch)", Float) = 0.1
        _Open ("How clear it is", Float) = 1
        _Rim ("Heaped-up air", Float) = 1
        _RimColor ("Its colour", Color) = (0.75, 0.86, 1, 1)
        _Hot ("Heated air", Color) = (1, 0.55, 0.22, 1)
        _HotPower ("Heated air's glow", Float) = 0
        _Seed ("Seed", Float) = 0
        _Life ("Seconds", Float) = 0
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 grab : TEXCOORD1; };
    v2f vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
    { v2f o; o.pos = UnityObjectToClipPos(vertex); o.uv = uv; o.grab = ComputeGrabScreenPos(o.pos); return o; }
    ENDCG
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
            sampler2D _FFWBareGround;
            float _Hole, _Band, _Open, _Rim, _HotPower, _Seed, _Life;
            float4 _RimColor, _Hot;
            float hash(float2 p) { p = frac(p * float2(0.1031, 0.1130)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float noise(float2 x)
            {
                float2 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }
            float fbm(float2 p) { return noise(p) * 0.5 + noise(p * 2.03 + 7) * 0.27 + noise(p * 4.1 + 3) * 0.15 + noise(p * 8.3) * 0.08; }

            float4 frag(v2f i) : SV_Target
            {
                float r = length(i.uv);
                float2 u = i.uv / max(r, 1e-4);
                // billows round its edge, and streaks thrown outwards
                float billow = fbm(i.uv * 9 + _Seed - u * _Life * 0.12) - 0.5;
                float streak = fbm(u * 7 + _Seed) * 0.6 + fbm(u * 19 + _Seed * 2) * 0.4;
                float edge = _Hole + 0.4 * _Band * billow;
                float width = max(_Band * 0.16, 0.002);
                float inside = smoothstep(edge, edge - width, r) * _Open;
                float out1 = max(r - edge, 0) / max(_Band * (0.25 + 0.55 * streak), 0.002);
                float rim = smoothstep(edge - width, edge, r) * exp(-out1 * out1 * 1.6) * saturate((1 - r) * 6) * _Rim;
                rim *= 0.55 + 0.9 * saturate(billow + 0.5);
                float3 bare = tex2Dproj(_FFWBareGround, i.grab).rgb;
                float hot = _HotPower * exp(-pow(abs(r - edge) / max(width * 0.8, 1e-4), 2));
                float3 air = _RimColor.rgb;
                float a = saturate(inside + rim * (1 - inside));
                float3 col = (bare * inside + air * rim * (1 - inside)) / max(a, 1e-4);
                return float4(col + _Hot.rgb * hot / max(a, 0.25), saturate(max(a, hot * 0.5)));
            }
            ENDCG
        }
    }
    Fallback Off
}
