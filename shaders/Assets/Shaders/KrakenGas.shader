Shader "FarFutureWeaponry/KrakenGas"
{
    // Far Future Weaponry: puts the Kraken's picture (Kraken.shader) into the scene, in the nebula: the gas has been drawn
    // already, all of it; where it swims, the gas between it and the camera is worked out again and stays in front of it.
    // On a sphere round it.
    Properties
    {
        _Kraken ("Its picture", 2D) = "black" {}
        _KrakenFar ("How far off it is", 2D) = "white" {}
        _Noise ("Noise", 3D) = "" {}
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One SrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"
            #include "GasBody.cginc"
            sampler2D _Kraken, _KrakenFar;
            float4x4 _ToPicture;    // (the world to its picture)
            float4x4 _ToCloud;      // (the world to the cloud's own frame)
            float4 _Seen;           // (the camera's place; w: a Kraken's length, in the cloud's frame)
            float4 _Texel;          // (one pixel of its picture)
            float _InGas;
            struct v2f { float4 pos : SV_POSITION; float4 clip : TEXCOORD0; float3 at : TEXCOORD1; };
            v2f vert(float4 vertex : POSITION)
            {
                v2f o; float4 w = mul(unity_ObjectToWorld, vertex);
                o.pos = UnityObjectToClipPos(vertex); o.clip = mul(_ToPicture, w); o.at = w.xyz; return o;
            }
            float3 Lit(float2 uv, float level) { return min(tex2Dlod(_Kraken, float4(uv, 0, level)).rgb, 1.5); }
            float Far(float2 uv) { return tex2Dlod(_KrakenFar, float4(uv, 0, 0)).r; }
            float4 frag(v2f i) : SV_Target
            {
                float2 uv = i.clip.xy / i.clip.w * 0.5 + 0.5;
                float4 k = tex2Dlod(_Kraken, float4(uv, 0, 0));
                // a soft glow round what's bright
                float3 glow = 0; float2 o = _Texel.xy * 6;
                glow += Lit(uv + o, 3) + Lit(uv - o, 3) + Lit(uv + float2(o.x, -o.y), 3) + Lit(uv - float2(o.x, -o.y), 3); o *= 3;
                glow += 0.7 * (Lit(uv + o, 5) + Lit(uv - o, 5) + Lit(uv + float2(o.x, -o.y), 5) + Lit(uv - float2(o.x, -o.y), 5));
                glow *= glow / (glow + 0.25) * 0.055; float3 c = k.rgb; float most = max(c.r, max(c.g, c.b));
                if (most + max(glow.r, glow.g) < 0.0006 && k.a > 0.998) discard;
                // (its light was added up as light; the game's picture isn't kept as light but as it looks)
                c = pow(max(c, 0), 1 / 2.2) + glow; float through = pow(saturate(k.a), 1 / 2.2);
                if (_InGas > 0.5)
                {
                    float far_ = min(Far(uv), min(min(Far(uv + float2(_Texel.x, 0)), Far(uv - float2(_Texel.x, 0))), min(Far(uv + float2(0, _Texel.y)), Far(uv - float2(0, _Texel.y)))));
                    if (far_ > 1e6) far_ = _Texel.z;       // (only its glow here: as far as its middle)
                    float3 eye = mul(_ToCloud, float4(_Seen.xyz, 1)).xyz, ray = mul(_ToCloud, float4(i.at, 1)).xyz - eye; ray /= max(length(ray), 1e-9);
                    float left; float3 gas = GasAlong(eye, ray, far_ * _Seen.w, i.pos.xy, left) * _Bright * 1.25;
                    // (veiled only half as much as it should be, and hiding what's behind it more: or it'd be lost in the glare)
                    float show = 1 - saturate((1 - left) * lerp(0.45 - 0.2 * _First.y, 1, saturate(4 * Shroud())) * _Bright);      // (the flash hides all of it)
                    through = pow(through, 2 + 3 * _First.y);     // (most of all at first, in the thick of it)
                    return float4(c * show + gas * (1 - through), through);
                }
                return float4(c, through);
            }
            ENDCG
        }
    }
    Fallback Off
}
