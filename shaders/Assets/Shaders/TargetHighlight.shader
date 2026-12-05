Shader "FarFutureWeaponry/TargetHighlight"
{
    // Far Future Weaponry: the Optical Tracking Camera's target, marked in its camera view (BDArmory's targeting camera
    // window). Drawn over the target's meshes (a PartOverlay that only the targeting camera's cameras see): a see-through
    // red fill with a bright red rim round its outline, pulsing gently. _Color: the red (alpha: the fill's strength).
    Properties
    {
        _Color ("Colour (alpha: fill)", Color) = (1,0.08,0.06,0.35)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite Off ZTest LEqual Cull Back
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Noise.cginc"
            float4 _Color;
            struct v2f { float4 pos:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.w=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.n=UnityObjectToWorldNormal(v.normal);
                return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float3 n=FfwNormalize(i.n,float3(0,1,0));
                float3 v=FfwNormalize(_WorldSpaceCameraPos-i.w,float3(0,1,0));
                float rim=1-abs(dot(n,v));
                float pulse=0.85+0.15*sin(_Time.y*5);
                float a=saturate(_Color.a+rim*rim*rim*0.9)*pulse;
                return float4(_Color.rgb*(1+rim*1.5),a);
            }
            ENDCG
        }
    }
    Fallback Off
}
