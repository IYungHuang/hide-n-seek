// The survivor's clothes: Standard-like, plus an optional hole around the owner's eye. Anything of the body that comes
// within _EyeClip metres of _EyePos is not drawn, so the collar, a shoulder or the inside of the chest never fills the
// lens. The others' copies leave _EyeClip at 0 and look like plain Standard.
Shader "HideNSeek/SurvivorBody"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.12
        _Metallic ("Metallic", Range(0,1)) = 0
        _EyeClip ("Eye clip radius", Float) = 0
        _EyePos ("Eye position", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness;
        half _Metallic;
        float _EyeClip;
        float4 _EyePos;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            if (_EyeClip > 0)
            {
                clip(distance(IN.worldPos, _EyePos.xyz) - _EyeClip);
            }

            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = c.a;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
