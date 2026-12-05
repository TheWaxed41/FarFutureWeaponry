Shader "FarFutureWeaponry/KrakenGlitch"
{
    // Far Future Weaponry: the K.R.A.K.E.N. missile's chromatic aberration. Drawn over the missile's own meshes (a
    // PartOverlay, additive, nothing written to depth): a red copy and a cyan copy of the missile, each pushed a few cm
    // to either side across the screen (along the camera's right), jumping to a new offset in glitchy steps (no sliding).
    // Each copy is cut into slices along the missile (its mesh's z) that jump on their own now and then, so the ghosts
    // tear. The copies are lit flat with a brighter rim, so they read as colour fringes round the missile's outline.
    // _Glitch.x (ModuleFFWGlitch drives it) is the strength: faint on the rail and in the editor, strong once fired.
    Properties
    {
        _Glitch ("Strength, seed, offset (m), steps a second", Vector) = (1,0,0.04,7)
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "Noise.cginc"
    float4 _Glitch;
    struct v2f { float4 pos:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1; };

    float H(float a, float b) { return FfwHash(float3(a, b, _Glitch.y)); }

    // How far ghost k (+1 red, -1 cyan) is pushed across the screen, in m: a new value every step, sometimes a big jump.
    float Push(float k, float slice)
    {
        float step=floor(_Time.y*_Glitch.w+k*0.37);
        float base=0.55+0.45*H(step,k*3.1);
        float jump=H(step,k*5.7)>0.85 ? 1.8 : 1;                        // (now and then much further)
        // A slice of it tears off on some steps.
        float tear=H(step*1.7+slice,k*7.3)>0.8 ? (H(step+slice,k*9.1)*2-1)*1.5 : 0;
        return k*(base*jump+tear)*_Glitch.z*saturate(_Glitch.x);
    }

    v2f Make(float4 vertex, float3 normal, float k)
    {
        v2f o;
        float slice=floor(vertex.z*3);                                   // (thirds of a metre along the missile)
        float3 w=mul(unity_ObjectToWorld,vertex).xyz;
        float3 right=UNITY_MATRIX_V[0].xyz;                              // (the camera's right, in world space)
        float3 up=UNITY_MATRIX_V[1].xyz;
        w+=right*Push(k,slice)+up*Push(k*0.3,slice+11)*0.3;
        o.pos=mul(UNITY_MATRIX_VP,float4(w,1));
        o.w=w;
        o.n=UnityObjectToWorldNormal(normal);
        return o;
    }

    float4 Ghost(v2f i, float3 colour, float k)
    {
        float3 n=FfwNormalize(i.n,float3(0,1,0));
        float3 v=FfwNormalize(_WorldSpaceCameraPos-i.w,float3(0,1,0));
        float rim=1-abs(dot(n,v));
        float flicker=0.75+0.25*step(0.3,FfwHash(float3(floor(_Time.y*23),k,_Glitch.y)));
        float a=(0.16+rim*rim*0.7)*flicker*saturate(_Glitch.x);
        return float4(colour*a,1);
    }

    v2f vertRed(appdata_base v) { return Make(v.vertex,v.normal,1); }
    v2f vertCyan(appdata_base v) { return Make(v.vertex,v.normal,-1); }
    float4 fragRed(v2f i):SV_Target { return Ghost(i,float3(1,0.08,0.12),1); }
    float4 fragCyan(v2f i):SV_Target { return Ghost(i,float3(0.05,0.85,1),-1); }
    ENDCG
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off ZTest LEqual Cull Back
        Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vertRed
            #pragma fragment fragRed
            #pragma target 3.0
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vertCyan
            #pragma fragment fragCyan
            #pragma target 3.0
            ENDCG
        }
    }
    Fallback Off
}
