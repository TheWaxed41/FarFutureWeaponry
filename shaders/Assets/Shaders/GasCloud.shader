Shader "FarFutureWeaponry/GasCloud"
{
    // Far Future Weaponry: a gas giant's gas blown off it: huge green and orange streamers and rings, which settle into a
    // green nebula. Stepped through along each pixel's ray, so it's there all round when the camera's inside it. On a
    // sphere of radius 1, the cloud's edge. Other bodies in it (its core, its moons) hide what's behind them.
    Properties
    {
        _Noise ("Noise", 3D) = "" {}
        _Axis ("Where it was struck", Vector) = (0, 1, 0, 0)
        _Sun ("Sunlight", Vector) = (0, 1, 0, 0)
        _Burst ("Streamers and rings, not nebula", Float) = 1
        _Heat ("Hot", Float) = 1
        _Thick ("How much gas", Float) = 1
        _Bright ("Brightness", Float) = 1
        _Life ("Drift", Float) = 0
        _Flash ("Just burst", Float) = 0
        _Hollow ("Blown clear round the core, to here", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            #include "GasBody.cginc"
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION) { v2f o; o.pos = UnityObjectToClipPos(vertex); o.dir = vertex.xyz; return o; }

            float4 frag(v2f i) : SV_Target
            {
                float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz, ray = normalize(i.dir - eye);
                float left; float3 sum = GasAlong(eye, ray, GasBlocked(eye, ray), i.pos.xy, left);
                if (left >= 1) discard;
                return float4(sum * _Bright * 1.25, saturate((1 - left) * 0.85 * _Bright));
            }
            ENDCG
        }
    }
    Fallback Off
}
