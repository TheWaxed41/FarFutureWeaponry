Shader "FarFutureWeaponry/PhaseBlur"
{
    // Far Future Weaponry: the Quantum Phase-Shift Missile not quite all in one place. Drawn over the missile's own
    // meshes (a PartOverlay, all additive, nothing written to depth):
    // - a shimmer on the missile itself: its rim glows, bands of light run along it (its mesh's z is the missile's
    //   axis), the surface trembles a little;
    // - two ghosts: faint copies of its outline (rim light only), each a little way off, hopping to a new place a few
    //   times a second (a quick slide, then a hold), flickering.
    // _Blur.x (ModuleFFWPhaseBlur drives it) is the strength: dim on the rail, stronger in flight, strongest close to
    // the target, just before it phases out.
    Properties
    {
        _Color ("Glow", Color) = (0.3,0.88,1,1)
        _Blur ("Strength, seed, ghost distance (m), -", Vector) = (1,0,0.5,0)
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "Noise.cginc"
    float4 _Color, _Blur;
    struct v2f { float4 pos:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1; float3 o:TEXCOORD2; };

    float3 Hash3(float s, float k)
    {
        return float3(FfwHash(float3(s,k,1.3)),FfwHash(float3(s,k,2.7)),FfwHash(float3(s,k,4.1)))*2-1;
    }

    // Where ghost k is: a random offset (mostly sideways), hopping a few times a second.
    float3 GhostOffset(float k)
    {
        float t=_Time.y*(2.5+k*1.3)+_Blur.y*7.13+k*3.7;
        float s=floor(t);
        float f=smoothstep(0,1,saturate((t-s)*5));
        float3 d=lerp(Hash3(s-1,k),Hash3(s,k),f);
        d.z*=0.4;
        float l=max(length(d),0.35);
        return d/l*_Blur.z*saturate(_Blur.x);
    }

    v2f Make(float4 vertex, float3 normal, float3 offset, float tremble)
    {
        v2f o;
        float3 p=vertex.xyz+offset;
        float jig=FfwNoise(p*14+_Time.y*float3(11,7,13))-0.5;
        p+=normal*jig*tremble;
        o.pos=UnityObjectToClipPos(float4(p,1));
        o.w=mul(unity_ObjectToWorld,float4(p,1)).xyz;
        o.n=UnityObjectToWorldNormal(normal);
        o.o=vertex.xyz;
        return o;
    }

    float Rim(v2f i)
    {
        float3 n=FfwNormalize(i.n,float3(0,1,0));
        float3 v=FfwNormalize(_WorldSpaceCameraPos-i.w,float3(0,1,0));
        return 1-abs(dot(n,v));
    }

    v2f vertShimmer(appdata_base v) { return Make(v.vertex,v.normal,float3(0,0,0),0.012*saturate(_Blur.x)); }
    v2f vertGhostA(appdata_base v) { return Make(v.vertex,v.normal,GhostOffset(1),0.02); }
    v2f vertGhostB(appdata_base v) { return Make(v.vertex,v.normal,GhostOffset(2),0.02); }

    float4 fragShimmer(v2f i):SV_Target
    {
        float rim=Rim(i);
        float r3=rim*rim*rim;
        float bands=sin(i.o.z*22-_Time.y*9)*0.5+0.5;
        bands*=bands; bands*=bands; bands*=bands;                 // (^8, by hand: thin bright bands)
        float sparkle=FfwNoise(i.o*30+_Time.y*float3(5,9,3));
        float k=(r3*0.7+bands*0.3*sparkle)*_Blur.x;
        return float4(_Color.rgb*k,1);
    }

    float4 Ghost(v2f i, float k)
    {
        float rim=Rim(i);
        float flicker=0.6+0.4*FfwNoise(float3(_Time.y*17,k*5,_Blur.y));
        float a=(rim*rim*0.55+0.04)*flicker*saturate(_Blur.x)*(1.2-0.3*k);
        return float4(_Color.rgb*a,1);
    }
    float4 fragGhostA(v2f i):SV_Target { return Ghost(i,1); }
    float4 fragGhostB(v2f i):SV_Target { return Ghost(i,2); }
    ENDCG
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off ZTest LEqual Cull Back
        Offset -1, -1          // (the shimmer lies on the missile's own surface)
        Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vertShimmer
            #pragma fragment fragShimmer
            #pragma target 3.0
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vertGhostA
            #pragma fragment fragGhostA
            #pragma target 3.0
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vertGhostB
            #pragma fragment fragGhostB
            #pragma target 3.0
            ENDCG
        }
    }
    Fallback Off
}
