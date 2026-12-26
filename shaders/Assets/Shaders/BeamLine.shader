Shader "FarFutureWeaponry/BeamLine"
{
    // Far Future Weaponry: a superlaser beam's core and glow: as KSP's additive particle shader draws them, but cut off along up to
    // two planes (a mirror's face at either end: the strip ends square, and its corners stuck out behind a tilted mirror).
    Properties
    {
        _MainTex ("Across the beam", 2D) = "white" {}
        _TintColor ("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            ColorMask RGB
            Cull Off ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST, _TintColor, _CutA, _CutB;      // (each: out of the face, and how far that is from the origin; 0: none)
            struct v2f { float4 pos : SV_POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };
            v2f vert(float4 vertex : POSITION, float4 color : COLOR, float2 uv : TEXCOORD0)
            {
                v2f o; o.pos = UnityObjectToClipPos(vertex); o.col = color * _TintColor; o.uv = uv * _MainTex_ST.xy + _MainTex_ST.zw;
                o.world = mul(unity_ObjectToWorld, float4(vertex.xyz, 1)).xyz; return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                clip(min(dot(i.world, _CutA.xyz) + _CutA.w, dot(i.world, _CutB.xyz) + _CutB.w));
                float4 c = 2 * i.col * tex2D(_MainTex, i.uv);
                c.a = saturate(c.a);
                return c;
            }
            ENDCG
        }
    }
}
