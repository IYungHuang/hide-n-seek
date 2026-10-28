Shader "HideNSeek/RetroIndustrialPostProcess"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}

        [Header(Convex Glass Optics)]
        _Curvature ("Spherical Glass Curvature", Range(0.0, 0.25)) = 0.09
        _CornerRoundness ("Bezel Corner Roundness", Range(10.0, 60.0)) = 24.0
        _BezelSmoothness ("Bezel Edge Smoothness", Range(0.001, 0.05)) = 0.012
        _GlassReflection ("Glass Specular Reflection", Range(0.0, 0.25)) = 0.05

        [Header(Phosphor and Electron Beam)]
        _ScanlineCount ("Scanline Count", Float) = 360.0
        _ScanlineDarkness ("Scanline Beam Gap Darkness", Range(0.0, 0.85)) = 0.42
        _BeamBloom ("Dynamic Beam Blooming", Range(0.0, 1.0)) = 0.65
        _PhosphorMask ("RGB Phosphor Mask Intensity", Range(0.0, 1.0)) = 0.38
        _ChromaSmear ("Horizontal Chroma Bleed", Range(0.0, 0.008)) = 0.0022

        [Header(CCTV Signal and Atmosphere)]
        _TapeRollNoise ("Tracking Roll Bar Intensity", Range(0.0, 0.15)) = 0.035
        _Flicker60Hz ("60Hz Electron Hum", Range(0.0, 0.05)) = 0.018
        _Vignette ("Tube Edge Vignette", Range(0.0, 1.0)) = 0.45
        _FilmGrain ("Analog Sensor Noise", Range(0.0, 0.1)) = 0.032

        [Header(Intermittent Static Glitch)]
        _GlitchBurstIntensity ("Intermittent Glitch Burst Intensity", Range(0.0, 1.0)) = 0.0
        _GlitchLineY ("Glitch Scanline Y Position", Range(0.0, 1.0)) = 0.5
        _GlitchLineHeight ("Glitch Scanline Band Height", Range(0.01, 0.25)) = 0.08
        _GlitchHorizontalShift ("Glitch Horizontal Shift", Range(-0.1, 0.1)) = 0.03

        [Header(Surveillance Color Grading)]
        _Contrast ("Contrast", Range(0.8, 1.8)) = 1.15
        _Saturation ("Saturation", Range(0.4, 1.4)) = 0.86
        _EmissiveBoost ("Emissive Highlight Boost", Range(1.0, 2.5)) = 1.45
        _ColdTint ("Cold Surveillance Tint", Color) = (0.92, 1.03, 1.02, 1.0)

        [Header(Dynamic Feedback)]
        _DamageFlash ("Damage / Alarm Flash Intensity", Range(0, 1)) = 0.0
        _DamageColor ("Damage Flash Color", Color) = (0.85, 0.05, 0.05, 1.0)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            float _Curvature;
            float _CornerRoundness;
            float _BezelSmoothness;
            float _GlassReflection;

            float _ScanlineCount;
            float _ScanlineDarkness;
            float _BeamBloom;
            float _PhosphorMask;
            float _ChromaSmear;

            float _TapeRollNoise;
            float _Flicker60Hz;
            float _Vignette;
            float _FilmGrain;

            float _GlitchBurstIntensity;
            float _GlitchLineY;
            float _GlitchLineHeight;
            float _GlitchHorizontalShift;

            float _Contrast;
            float _Saturation;
            float _EmissiveBoost;
            float4 _ColdTint;

            float _DamageFlash;
            float4 _DamageColor;

            // Physical spherical convex lens distortion
            float2 DistortSpherical(float2 uv, float k)
            {
                float2 p = (uv - 0.5) * 2.0;
                float r2 = dot(p, p);
                float f = 1.0 + r2 * (k * 0.75 + r2 * (k * 0.45));
                p *= f;
                return p * 0.5 + 0.5;
            }

            // Superellipse rounded bezel mask
            float BezelMask(float2 uv, float roundness, float smoothness)
            {
                float2 p = abs((uv - 0.5) * 2.0);
                float d = pow(pow(p.x, roundness) + pow(p.y, roundness), 1.0 / roundness);
                return 1.0 - smoothstep(1.0 - smoothness, 1.0, d);
            }

            // High frequency pseudo-random hash
            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            // Trinitron RGB phosphor vertical stripe triads
            float3 PhosphorTriad(float screenPixelX, float intensity)
            {
                int subpixel = int(fmod(screenPixelX, 3.0));
                float3 mask = float3(0.72, 0.72, 0.72);
                if (subpixel == 0)
                    mask = float3(1.38, 0.68, 0.68); // Red
                else if (subpixel == 1)
                    mask = float3(0.68, 1.38, 0.68); // Green
                else
                    mask = float3(0.68, 0.68, 1.38); // Blue

                return lerp(float3(1.0, 1.0, 1.0), mask, intensity);
            }

            fixed4 frag (v2f_img i) : SV_Target
            {
                // 1. Spherical Thick Glass Convex Curvature
                float2 uv = DistortSpherical(i.uv, _Curvature);

                // Bezel Mask (rounded glass tube boundary)
                float bezel = BezelMask(uv, _CornerRoundness, _BezelSmoothness);
                if (bezel <= 0.0001)
                {
                    return fixed4(0.015, 0.016, 0.019, 1.0); // Dark monitor housing
                }

                // 2. Intermittent Static Glitch Burst & Horizontal Scanline Tear
                float glitchBand = 0.0;
                if (_GlitchBurstIntensity > 0.001)
                {
                    glitchBand = smoothstep(_GlitchLineHeight, 0.0, abs(uv.y - _GlitchLineY));
                    uv.x += glitchBand * _GlitchHorizontalShift * _GlitchBurstIntensity;

                    // Re-evaluate bezel if UV shifted outside
                    bezel = BezelMask(uv, _CornerRoundness, _BezelSmoothness);
                    if (bezel <= 0.0001)
                    {
                        return fixed4(0.015, 0.016, 0.019, 1.0);
                    }
                }

                // Analog Line Jitter (rare micro-twitch)
                float twitch = (sin(uv.y * 280.0 + _Time.y * 35.0) > 0.985 ? 1.0 : 0.0) * 0.0012;
                uv.x += twitch;

                // 3. Composite Video Chroma Smear & RGB Sampling
                float2 hSmear = float2(_ChromaSmear, 0.0);
                float r = tex2D(_MainTex, uv + hSmear * 1.6).r;
                float g = tex2D(_MainTex, uv).g;
                float b = tex2D(_MainTex, uv - hSmear * 1.1).b;
                float3 col = float3(r, g, b);

                // Phosphor halation bloom on bright highlights
                float luma = dot(col, float3(0.299, 0.587, 0.114));
                float3 bleedTap = tex2D(_MainTex, uv + hSmear * 3.5).rgb;
                col += bleedTap * saturate(dot(bleedTap, float3(0.3, 0.6, 0.1)) - 0.5) * 0.22;

                // 4. Intermittent Static Snow / White Noise Burst
                if (_GlitchBurstIntensity > 0.001)
                {
                    float staticSnow = Hash(uv * 18.0 + frac(_Time.y * 67.0));
                    float snowAmount = _GlitchBurstIntensity * (0.35 + 0.65 * glitchBand);
                    col = lerp(col, float3(staticSnow, staticSnow * 1.08, staticSnow * 0.96), snowAmount * 0.75);
                }

                // 5. Dynamic Scanlines with Beam Blooming
                float scanPos = uv.y * _ScanlineCount;
                float beam = sin(scanPos * 6.2831853) * 0.5 + 0.5;
                float bloomGap = lerp(_ScanlineDarkness, _ScanlineDarkness * (1.0 - _BeamBloom), saturate(luma * 1.3));
                float scanline = 1.0 - bloomGap * (1.0 - beam);
                col *= scanline;

                // 6. RGB Phosphor Aperture Grille Mask
                float3 phosphor = PhosphorTriad(i.pos.x, _PhosphorMask);
                col *= phosphor;

                // 7. Surveillance Contrast, Saturation & Cold Phosphor Tint
                col = ((col - 0.5) * _Contrast) + 0.5;
                luma = dot(col, float3(0.299, 0.587, 0.114));
                col = lerp(float3(luma, luma, luma), col, _Saturation);
                col *= _ColdTint.rgb;

                // Boost intense emissive neon (biochemist green pipes & brute red visor)
                float emissiveFactor = smoothstep(0.48, 0.95, luma);
                col = lerp(col, col * _EmissiveBoost, emissiveFactor);

                // Lift deep blacks to cold surveillance steel
                col = max(col, float3(0.014, 0.018, 0.022));

                // 8. Glass Specular Glare (Overhead reflection on convex surface)
                float2 glarePos = float2(0.5, 0.28);
                float glareDist = length((uv - glarePos) * float2(1.0, 2.0));
                float glare = smoothstep(0.45, 0.08, glareDist) * _GlassReflection;
                col += float3(glare * 0.85, glare * 0.95, glare * 1.05);

                // 9. 60Hz Power Hum & Rolling Sync Tracking Noise
                float hum = 1.0 - _Flicker60Hz * sin(_Time.y * 120.0 * 3.14159265);
                col *= hum;

                float roll = frac(_Time.y * 0.07);
                float bandDist = abs(frac(uv.y - roll) - 0.5);
                float rollBand = smoothstep(0.035, 0.0, bandDist) * _TapeRollNoise;
                col += float3(rollBand, rollBand * 1.1, rollBand * 1.2);

                // 10. Edge Vignette & Analog Noise
                float2 centerDir = (uv - 0.5) * 2.0;
                float vigDist = dot(centerDir, centerDir) * 0.5;
                float vig = 1.0 - saturate(vigDist * _Vignette);
                col *= vig;

                float grain = (Hash(uv + frac(_Time.y * 4.3)) - 0.5) * _FilmGrain;
                col += grain;

                // 11. Dynamic Damage & Alarm Flash Overlays
                float activeFlash = _DamageFlash;
                if (activeFlash > 0.001)
                {
                    col = lerp(col, _DamageColor.rgb, activeFlash * (1.0 - vig * 0.6));
                }

                // 12. Bezel Border Outer Frame Blend
                col = lerp(fixed3(0.015, 0.016, 0.019), col, bezel);

                return fixed4(saturate(col), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
