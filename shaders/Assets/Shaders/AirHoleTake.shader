Shader "FarFutureWeaponry/AirHoleTake"
{
    // Far Future Weaponry: keeps the picture so far (drawn before any atmosphere or cloud) for AirHole; draws nothing.
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        GrabPass { "_FFWBareGround" }
        Pass
        {
            ColorMask 0
            ZWrite Off
            ZTest Always
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 vert(float4 vertex : POSITION) : SV_POSITION { return UnityObjectToClipPos(vertex); }
            float4 frag() : SV_Target { return 0; }
            ENDCG
        }
    }
    Fallback Off
}
