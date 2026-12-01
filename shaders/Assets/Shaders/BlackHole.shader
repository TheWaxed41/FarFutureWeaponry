Shader "FarFutureWeaponry/BlackHole"
{
    // Far Future Weaponry: the Gravity Bomb's core, a tiny black hole (after Helldivers 2's Meridian): drawn on a sphere
    // mesh round its object's origin. For each pixel, the impact parameter b (how close its view ray passes the centre,
    // 0 at the centre, 1 at the sphere's edge): inside the horizon black; just outside it a thin, bright photon ring,
    // brighter on one side; then a swirling violet and blue accretion spiralling in; and behind it all a copy of the
    // screen (an unnamed GrabPass) bent like a point lens, so the cavity's nebula and the bars wrap round the hole. At
    // the sphere's edge the bending fades to none, so the sphere's outline doesn't show. _EmissiveColor (ModuleFFWArmGlow
    // drives it) tints and brightens the ring and the swirl.
    Properties
    {
        _EmissiveColor ("Glow (ArmGlow)", Color) = (0.6,0.25,1,1)
        _Shape ("Mesh radius (m), horizon, ring, lens strength", Vector) = (0.18,0.36,0.42,0.35)
        _Swirl ("Spin speed, twist, -, -", Vector) = (1.2,2.5,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Opaque" "IgnoreProjector"="True" }
        GrabPass { }      // (unnamed: grabbed per draw, by the camera drawing it)
        Pass
        {
            ZWrite On ZTest LEqual Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Noise.cginc"
            sampler2D _GrabTexture;
            float4 _EmissiveColor, _Shape, _Swirl;
            struct v2f { float4 pos:SV_POSITION; float3 view:TEXCOORD0; float4 grab:TEXCOORD1; float4 grabC:TEXCOORD2; float3 centre:TEXCOORD3; float radius:TEXCOORD4; };
            v2f vert(float4 vertex:POSITION)
            {
                v2f o;
                o.pos=UnityObjectToClipPos(vertex);
                o.view=UnityObjectToViewPos(vertex.xyz);
                o.grab=ComputeGrabScreenPos(o.pos);
                o.grabC=ComputeGrabScreenPos(UnityObjectToClipPos(float4(0,0,0,1)));
                o.centre=UnityObjectToViewPos(float3(0,0,0));
                o.radius=_Shape.x*length(mul((float3x3)unity_ObjectToWorld,float3(1,0,0)));
                return o;
            }
            float4 frag(v2f i):SV_Target
            {
                // The ray's closest approach to the centre: b, and the angle round it on screen.
                float3 d=FfwNormalize(i.view,float3(0,0,-1));
                float3 q=d*dot(i.centre,d)-i.centre;
                float b=saturate(length(q)/max(i.radius,1e-4));
                float ang=atan2(q.y,q.x);
                float h=_Shape.y, rr=_Shape.z;
                // The lens: the background seen at b comes from beta = b - E^2/b (a point lens), faded out at the edge.
                float2 uv=i.grab.xy/i.grab.w, uvC=i.grabC.xy/i.grabC.w;
                float fade=1-smoothstep(0.7,1.0,b);
                float e2=_Shape.w*_Shape.w*fade;
                float beta=b-e2/max(b,h);
                float2 src=uvC+(uv-uvC)*(beta/max(b,1e-3));
                float3 back=tex2D(_GrabTexture,src).rgb;
                float glow=max(_EmissiveColor.r,max(_EmissiveColor.g,_EmissiveColor.b));
                float3 tint=_EmissiveColor.rgb/max(glow,1e-3);
                // The accretion: noise in a spiral that turns with time, sampled on a circle (no seam at the angle's wrap).
                float t=_Time.y*_Swirl.x;
                float u=ang+_Swirl.y*log(max(b,1e-3))-t;
                float3 p=float3(cos(u)*2.2,sin(u)*2.2,b*7-t*0.4);
                float n=FfwFbm(p*1.3);
                float streak=pow(saturate(n*1.6-0.35),1.5);
                float band=smoothstep(h,rr+0.02,b)*(1-smoothstep(0.55,0.97,b));
                float swirl=streak*band;
                float3 swirlCol=lerp(float3(0.15,0.12,0.9),tint*1.3+float3(0.25,0.05,0.2),saturate(n*1.5-0.2));
                // The photon ring: thin and bright, whiter at its middle, brighter on one side (as if spinning).
                float side=0.65+0.35*cos(ang-0.6);
                float x1=(b-rr)/0.025, x2=(b-rr)/0.09;     // (squared by hand: pow of a negative is NaN)
                float ring=exp(-x1*x1)*side;
                float halo=exp(-x2*x2)*0.35;
                float3 col=back*(1-0.75*swirl)+swirlCol*swirl*(0.6+1.6*glow);
                col+=(tint*(ring*2.4+halo)+float3(1,0.85,1)*ring*ring*0.9)*(0.5+1.5*glow);
                // The horizon: black, with the ring's glow just bleeding over its edge.
                float inside=1-smoothstep(h-0.015,h+0.01,b);
                col=lerp(col,tint*0.04*ring,inside);
                return float4(col,1);
            }
            ENDCG
        }
    }
    Fallback Off
}
