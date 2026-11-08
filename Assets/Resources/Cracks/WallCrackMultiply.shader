// The cracks drawn on a cracked wall (D-082): a grayscale picture on white, multiplied onto whatever is behind it, so white leaves the
// wall as it is and the cracks darken it in the wall's own colour. Unlit (the wall behind is lit already); fog takes the multiplier back
// to white, as it does the wall. Kept under Resources so a player build includes it (CrackedWall finds it by name).
Shader "HideNSeek/WallCrackMultiply"
{
    Properties
    {
        _MainTex ("Cracks (white = none)", 2D) = "white" {}
        _Strength ("Strength", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend DstColor Zero
        ZWrite Off
        Cull Back
        // No depth offset: the cracks sit 2-3 mm off the plug, behind the sector sign 5 mm off it, and an offset pulled them in front of the sign.

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Strength;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed shade = tex2D(_MainTex, i.uv).r;
                fixed4 col = fixed4(lerp(1, shade, _Strength).xxx, 1);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, fixed4(1, 1, 1, 1));
                return col;
            }
            ENDCG
        }
    }
}
