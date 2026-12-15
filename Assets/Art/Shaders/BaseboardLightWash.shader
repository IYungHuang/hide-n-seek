Shader "HideNSeek/BaseboardLightWash"
{
    Properties
    {
        _Color ("Wash Color", Color) = (0.20, 0.90, 0.82, 1.0)
        _Intensity ("Intensity", Float) = 0.55
        _Falloff ("Falloff Power", Float) = 2.3
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            fixed4 _Color;
            float _Intensity;
            float _Falloff;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // uv.y = 0 right at the glowing light strip, uv.y = 1 at the far fade edge
                float distFade = pow(saturate(1.0 - i.uv.y), _Falloff);
                // Soft longitudinal taper at both ends of each strip segment
                float endTaper = smoothstep(0.0, 0.08, i.uv.x) * smoothstep(1.0, 0.92, i.uv.x);
                // Subtle world-space surface variation so it reads like real floor/wall grime bounce
                float grime = 0.88 + 0.12 * sin(i.worldPos.x * 3.7 + i.worldPos.z * 2.9);
                float alpha = distFade * endTaper * grime * _Intensity;
                return fixed4(_Color.rgb * alpha, 1.0);
            }
            ENDCG
        }
    }
}
