Shader "FarFutureWeaponry/Mirror"
{
    // Far Future Weaponry: the MD-83-L Mirrorball's mirror faces. Reflects a cubemap the plugin renders from the core
    // (_Cube: craft, ground, water and the other mines), with a sun glint and a touch of Fresnel. Forward only, opaque:
    // with Deferred it's drawn in the forward pass after the G-buffer. No screen copy (GrabPass).
    Properties
    {
        _Cube ("Reflections", Cube) = "black" {}
        _Tint ("Mirror tint", Color) = (0.92,0.94,0.97,1)
        _Base ("Base colour", Color) = (0.02,0.02,0.025,1)
        _Exposure ("Exposure", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            samplerCUBE _Cube;
            float4 _Tint, _Base, _LightColor0;
            float _Exposure;
            struct v2f { float4 pos:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1; };
            v2f vert(float4 vertex:POSITION, float3 normal:NORMAL)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.w = mul(unity_ObjectToWorld, vertex).xyz;
                o.n = UnityObjectToWorldNormal(normal);
                return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float3 n = normalize(i.n);
                float3 v = normalize(_WorldSpaceCameraPos - i.w);
                float3 r = reflect(-v, n);
                float3 refl = texCUBE(_Cube, r).rgb * _Exposure;
                float fres = pow(1 - saturate(dot(n, v)), 5);
                float3 glint = pow(saturate(dot(r, normalize(_WorldSpaceLightPos0.xyz))), 600) * _LightColor0.rgb * 6;
                float3 c = _Base.rgb + refl * _Tint.rgb * (0.85 + 0.15 * fres) + glint;
                return float4(c, 1);
            }
            ENDCG
        }
    }
    Fallback "VertexLit"
}
