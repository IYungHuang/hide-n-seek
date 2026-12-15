Shader "HideNSeek/VolumetricLightShaft"
{
    Properties
    {
        _Color ("Beam Color", Color) = (1, 0.72, 0.42, 1)
        _Intensity ("Peak Alpha", Range(0, 0.5)) = 0.08
        _EdgePower ("Fresnel Soft Edge Power", Range(0.5, 5.0)) = 2.2
        _SoftFade ("Depth Soft Fade Distance", Range(0.1, 4.0)) = 1.4
        _NearFade ("Camera Near Fade Distance", Range(0.5, 4.0)) = 2.0
        _DustStrength ("Dust Noise Strength", Range(0, 1)) = 0.42
    }
    SubShader
    {
        Tags { "Queue"="Transparent+100" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Back

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float eyeZ : TEXCOORD4;
            };

            sampler2D _CameraDepthTexture;
            fixed4 _Color;
            float _Intensity;
            float _EdgePower;
            float _SoftFade;
            float _NearFade;
            float _DustStrength;

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float SmoothNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.screenPos = ComputeScreenPos(o.pos);
                o.eyeZ = -UnityObjectToViewPos(v.vertex).z;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // 1. Fresnel soft edge fade: grazing edges smoothly reach 0 alpha (no paper-cone outline!)
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                float ndv = abs(dot(normalize(i.worldNormal), viewDir));
                float edgeFade = pow(saturate(ndv), _EdgePower);

                // 2. Camera near-distance fade so walking into a shaft never draws a giant triangle over the lens
                float camDist = length(_WorldSpaceCameraPos - i.worldPos);
                float nearFade = smoothstep(0.45, _NearFade, camDist);

                // 3. Soft depth fade where the shaft intersects floors, walls, or props
                float rawDepth = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos));
                float sceneZ = LinearEyeDepth(rawDepth);
                float depthFade = saturate((sceneZ - i.eyeZ) / max(0.05, _SoftFade));

                // 4. Longitudinal falloff from vertex alpha + subtle drifting dust noise
                float2 dustUV1 = float2(i.uv.x * 4.0 + _Time.y * 0.03, i.uv.y * 3.0 - _Time.y * 0.05);
                float2 dustUV2 = float2(i.uv.x * 7.0 - _Time.y * 0.02, i.uv.y * 5.0 + _Time.y * 0.04);
                float dust = 0.5 * SmoothNoise(dustUV1) + 0.5 * SmoothNoise(dustUV2);
                float dustMod = lerp(1.0, 0.55 + dust * 0.9, _DustStrength);

                float alpha = i.color.a * _Intensity * edgeFade * nearFade * depthFade * dustMod;
                fixed3 rgb = i.color.rgb * _Color.rgb;
                return fixed4(rgb, saturate(alpha));
            }
            ENDCG
        }
    }
    Fallback Off
}
