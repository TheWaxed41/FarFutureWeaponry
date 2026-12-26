Shader "FarFutureWeaponry/OutsideSky"
{
    // Far Future Weaponry: what's seen past the ground out of the VAB's and SPH's doors once Kerbin's a fragment: no air, so
    // the stars down to the horizon, and the burnt ground on out to it. A skybox.
    Properties
    {
        _Stars ("The stars", Cube) = "black" {}
        _HasStars ("It has them", Float) = 0
        _Land ("The ground far off", Color) = (0.10, 0.10, 0.098, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            samplerCUBE _Stars;
            float4x4 _Turn;      // the editor's directions to the world's as the stars were taken
            float _HasStars;
            float4 _Land;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION) { v2f o; o.pos = UnityObjectToClipPos(vertex); o.dir = vertex.xyz; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 stars = texCUBE(_Stars, mul((float3x3)_Turn, d)).rgb * _HasStars;
                float edge = max(fwidth(d.y), 1e-4);
                return float4(lerp(_Land.rgb, stars, saturate(0.5 + (d.y + 0.004) / edge)), 1);
            }
            ENDCG
        }
    }
}
