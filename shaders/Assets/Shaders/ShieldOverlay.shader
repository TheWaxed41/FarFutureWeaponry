Shader "FarFutureWeaponry/ShieldOverlay"
{
    // Far Future Weaponry: the force field, a thin electric-blue layer over the craft's parts. A steady outline (brighter
    // where the surface turns away from the eye) with a slow crawling shimmer; as it comes up, a bright band sweeps out over
    // the hull from its middle (_Wave); each blocked hit lights a bright spot that fades (_Hit0..3: position, age).
    // 2.1.0: a faint hexagonal grid, fixed to the craft (_HexFrame: the root part's world-to-local matrix; projected on
    // the craft's three axes by the surface's facing), spreads out from the generator as it comes up (_Hex.x: how far it
    // has reached, m) with a bright front, then stays.
    Properties
    {
        _Color ("Colour", Color) = (0.3,0.65,1,1)
        _Wave ("Sweep origin xyz, radius (m; <0 none)", Vector) = (0,0,0,-1)
        _ShieldState ("Level 0-1, time, -, -", Vector) = (1,0,0,0)
        _Hit0 ("Hit 0: xyz, age (s; <0 none)", Vector) = (0,0,0,-1)
        _Hit1 ("Hit 1", Vector) = (0,0,0,-1)
        _Hit2 ("Hit 2", Vector) = (0,0,0,-1)
        _Hit3 ("Hit 3", Vector) = (0,0,0,-1)
        _Hex ("Hex grid: reach (m; <0 none), cell size (m), strength, line width", Vector) = (-1,0.6,0.22,0.07)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite Off ZTest LEqual Cull Back
            Offset -1, -1
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Noise.cginc"
            float4 _Color, _Wave, _ShieldState, _Hit0, _Hit1, _Hit2, _Hit3, _Hex;
            float4x4 _HexFrame;
            struct v2f { float4 pos:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1; };
            v2f vert(float4 vertex:POSITION, float3 normal:NORMAL)
            {
                v2f o;
                o.pos=UnityObjectToClipPos(vertex);
                o.w=mul(unity_ObjectToWorld,vertex).xyz;
                o.n=UnityObjectToWorldNormal(normal);
                return o;
            }
            float Hit(float4 h,float3 w)
            {
                if(h.w<0||h.w>0.6) return 0;
                float d=distance(w,h.xyz);
                return exp(-d*d/4)*(1-h.w/0.6)*3;
            }
            // Nearness to the edge of the hexagonal cell p (in cells) falls in: 1 on an edge, 0 in the middle.
            float HexLine(float2 p,float width)
            {
                const float2 s=float2(1,1.7320508);
                float4 c=floor(float4(p,p-float2(0.5,1))/s.xyxy)+0.5;
                float4 h=float4(p-c.xy*s,p-(c.zw+0.5)*s);
                float2 q=dot(h.xy,h.xy)<dot(h.zw,h.zw)?h.xy:h.zw;
                q=abs(q);
                float d=max(dot(q,s*0.5),q.x);   // 0 at the centre, 0.5 on an edge
                return smoothstep(0.5-width,0.5-0.25*width,d);
            }
            float HexGrid(float3 w,float3 n)
            {
                float3 p=mul(_HexFrame,float4(w,1)).xyz/max(_Hex.y,0.05);
                float3 m=mul((float3x3)_HexFrame,n);
                float3 b=pow(abs(m),4); b/=max(b.x+b.y+b.z,1e-4);
                float width=clamp(_Hex.w,0.01,0.3);
                return b.x*HexLine(p.yz,width)+b.y*HexLine(p.xz,width)+b.z*HexLine(p.xy,width);
            }
            float4 frag(v2f i):SV_Target
            {
                float3 v=FfwNormalize(_WorldSpaceCameraPos-i.w,float3(0,1,0));
                float rim=1-abs(dot(FfwNormalize(i.n,v),v));
                float shimmer=0.7+0.6*FfwNoise(i.w*0.9+_ShieldState.y*float3(0.3,0.8,0.2));
                float k=(0.08+0.9*rim*rim*rim)*shimmer*_ShieldState.x;
                if(_Wave.w>=0)
                {
                    float x=distance(i.w,_Wave.xyz)-_Wave.w;
                    k+=1.5*exp(-x*x/0.8);
                }
                if(_Hex.x>=0)
                {
                    float x=_Hex.x-distance(i.w,_Wave.xyz);   // how far behind the grid's front this point is (m)
                    float grid=HexGrid(i.w,i.n);
                    float drift=0.75+0.5*FfwNoise(i.w*0.35+_ShieldState.y*float3(0.05,0.12,0.08));
                    k+=grid*(_Hex.z*saturate(x/1.5)*drift*_ShieldState.x+1.6*exp(-x*x/1.2));
                }
                k+=Hit(_Hit0,i.w)+Hit(_Hit1,i.w)+Hit(_Hit2,i.w)+Hit(_Hit3,i.w);
                return float4(max(_Color.rgb*k,0),0);
            }
            ENDCG
        }
    }
    Fallback Off
}
