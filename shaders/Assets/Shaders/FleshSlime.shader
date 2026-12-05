Shader "FarFutureWeaponry/FleshSlime"
{
    // Far Future Weaponry: the Living Flesh's slime, a thin, mostly clear film creeping over a part's hull from the hit.
    // A net of fine dark-red veins (ridged noise in the part's own space, so it stays put on it) over a faint wet sheen.
    // The film covers everything closer to the hit (_Front.xyz, world) than the front (_Front.w, metres), its edge
    // fingered by noise; the veins reach a little ahead of the sheet, and a band behind the front is brighter. Far behind,
    // a faint film stays, breathing slowly.
    Properties
    {
        _Front ("Hit point (world xyz), front radius (m)", Vector) = (0,0,0,0)
        _Slime ("Seed, edge band (m), finger depth (m), vein lead (m)", Vector) = (0,0.9,1.2,0.8)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-9" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            ZWrite Off ZTest LEqual Cull Back
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"
            #include "Noise.cginc"
            float4 _Front, _Slime;
            struct v2f { float4 pos:SV_POSITION; float3 op:TEXCOORD0; float3 wp:TEXCOORD1; float3 n:TEXCOORD2; };
            v2f vert(float4 vertex:POSITION, float3 normal:NORMAL)
            {
                v2f o;
                o.pos=UnityObjectToClipPos(vertex);
                o.wp=mul(unity_ObjectToWorld,vertex).xyz;
                o.op=vertex.xyz;
                o.n=mul((float3x3)unity_ObjectToWorld,normal);     // (normalised per pixel, NaN-safe)
                return o;
            }
            // A thin ridge where the noise crosses its middle: a net of branching lines.
            float Ridge(float x, float sharp) { return pow(saturate(1-abs(x*2-1)*1.6), sharp); }
            float4 frag(v2f i):SV_Target
            {
                float3 p=i.op*2.4+_Slime.x;
                float n1=FfwFbm(p), n2=FfwFbm(p*2.3+11.7);
                float veins=saturate(Ridge(n1,10)+0.6*Ridge(n2,14));

                // How far the film has come: the front, fingered by noise, with the veins leading it.
                float d=distance(i.wp,_Front.xyz);
                float r=_Front.w-_Slime.z*FfwFbm(p*0.35+3.1);
                float sheet=1-smoothstep(r-0.3,r+0.05,d);
                float lead=(1-smoothstep(r,r+max(_Slime.w,0.01),d))*veins;
                float behind=max(r-d,0);
                float edge=sheet*(1-smoothstep(0,max(_Slime.y,0.01),behind));
                float cover=max(sheet,lead);
                if(cover<0.01) discard;

                // Slow pulses running out along the film from the hit, and a slow breathing once it's settled.
                float t=_Time.y;
                float pulse=0.8+0.2*sin(t*2.2-d*1.4+n1*7);

                float aSheet=sheet*(0.045+0.09*edge);
                float aVein=max(lead,sheet*veins)*(0.2+0.25*edge)*pulse;
                float a=saturate(aSheet+aVein);

                float3 n=FfwNormalize(i.n,float3(0,1,0));
                float3 l=FfwNormalize(_WorldSpaceLightPos0.xyz,float3(0,1,0));
                float3 v=FfwNormalize(_WorldSpaceCameraPos-i.wp,n);
                float ndl=saturate(dot(n,l));
                float3 albedo=lerp(float3(0.5,0.08,0.09),float3(0.22,0.01,0.02),saturate(veins*1.5));
                float3 lit=albedo*(ShadeSH9(float4(n,1))+_LightColor0.rgb*ndl);
                // Wet: a tight highlight over the sheet.
                float spec=pow(saturate(dot(n,FfwNormalize(l+v,n))),70)*ndl*sheet;
                lit+=_LightColor0.rgb*spec*0.7;
                a=saturate(a+spec*0.35);
                // A faint glow along the advancing edge.
                lit+=float3(0.35,0.02,0.03)*edge*(0.25+0.35*veins)*pulse;
                return float4(clamp(lit,0,4),a);
            }
            ENDCG
        }
    }
    Fallback Off
}
