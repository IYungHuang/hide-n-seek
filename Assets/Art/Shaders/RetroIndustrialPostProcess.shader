Shader "Hidden/RetroIndustrialPostProcess"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _VignetteIntensity ("Vignette Intensity", Range(0, 1)) = 0.40
        _VignetteColor ("Vignette Color", Color) = (0.01, 0.012, 0.018, 1.0)
        _ScanlineIntensity ("Scanline Intensity", Range(0, 0.5)) = 0.075
        _ScanlineCount ("Scanline Count", Float) = 480.0
        _ChromaticAberration ("Chromatic Aberration", Range(0, 0.05)) = 0.0035
        _Distortion ("Distortion (Curvature)", Range(-0.15, 0.15)) = 0.035
        _FilmGrain ("Film Grain", Range(0, 0.15)) = 0.022
        _Contrast ("Contrast", Range(0.5, 2.0)) = 1.10
        _Saturation ("Saturation", Range(0.0, 2.0)) = 0.88
        _EmissiveBoost ("Emissive Boost", Range(1.0, 3.0)) = 1.30
        _DamageFlash ("Damage / Alarm Flash Intensity", Range(0, 1)) = 0.0
        _DamageColor ("Damage Flash Color", Color) = (0.75, 0.05, 0.05, 1.0)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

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
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _VignetteIntensity;
            float4 _VignetteColor;
            float _ScanlineIntensity;
            float _ScanlineCount;
            float _ChromaticAberration;
            float _Distortion;
            float _FilmGrain;
            float _Contrast;
            float _Saturation;
            float _EmissiveBoost;
            float _DamageFlash;
            float4 _DamageColor;

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            // Radial barrel curvature
            float2 DistortUV(float2 uv, float k)
            {
                float2 centered = uv - 0.5;
                float r2 = dot(centered, centered);
                float f = 1.0 + r2 * k;
                return 0.5 + centered * f;
            }

            // High-frequency pseudo-random noise generator
            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 1. Barrel Curvature
                float2 uv = DistortUV(i.uv, _Distortion);

                // Bezel crop outside curved boundaries
                if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0)
                {
                    return fixed4(0.01, 0.012, 0.018, 1.0);
                }

                // 2. Chromatic Aberration (Radial RGB fringing)
                float2 dir = uv - 0.5;
                float dist = length(dir);
                float2 caOffset = dir * dist * _ChromaticAberration;

                fixed4 col;
                col.r = tex2D(_MainTex, uv + caOffset).r;
                col.g = tex2D(_MainTex, uv).g;
                col.b = tex2D(_MainTex, uv - caOffset).b;
                col.a = 1.0;

                // 3. Emissive Highlight Boost (Enhances glowing eyes, pipes & alarms)
                float lum = dot(col.rgb, float3(0.299, 0.587, 0.114));
                float brightFactor = smoothstep(0.55, 1.0, lum);
                col.rgb = lerp(col.rgb, col.rgb * _EmissiveBoost, brightFactor);

                // 4. Industrial Contrast and Cool Desaturation
                col.rgb = ((col.rgb - 0.5) * _Contrast) + 0.5;
                lum = dot(col.rgb, float3(0.299, 0.587, 0.114));
                col.rgb = lerp(float3(lum, lum, lum), col.rgb, _Saturation);
                col.rgb = max(col.rgb, float3(0.012, 0.016, 0.022));

                // 5. Scanlines
                float scanline = sin(uv.y * _ScanlineCount * 6.2831853) * 0.5 + 0.5;
                col.rgb *= (1.0 - _ScanlineIntensity * (1.0 - scanline));

                // 6. Dynamic Vignette and Damage/Alarm Pulse
                float vigIntensity = _VignetteIntensity + (_DamageFlash * 0.35);
                float vignette = smoothstep(0.72, 0.72 - vigIntensity * 0.45, dist);
                fixed3 vigColor = lerp(_VignetteColor.rgb, _DamageColor.rgb, _DamageFlash);
                col.rgb = lerp(vigColor, col.rgb, vignette);

                // 7. Subtle Film Grain
                float grain = (Hash(uv + frac(_Time.y * 3.7)) - 0.5) * _FilmGrain;
                col.rgb += grain;

                return saturate(col);
            }
            ENDCG
        }
    }
    Fallback Off
}
