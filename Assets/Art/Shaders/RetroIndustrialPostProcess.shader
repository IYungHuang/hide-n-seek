Shader "HideNSeek/RetroIndustrialPostProcess"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}

        [Header(Power Sequence and Signal Hold)]
        _PowerOn ("Tube Electron Beam Power", Range(0.0, 1.5)) = 1.0
        _PowerCollapse ("Vertical Scan Collapse", Range(0.0, 1.0)) = 0.0
        _PowerLineY ("Collapsed Line Height", Range(0.0, 1.0)) = 0.5
        _Afterglow ("Phosphor Residual Afterglow", Range(0.0, 1.0)) = 0.0
        _SyncLoss ("Vertical Hold Sync Loss", Range(0.0, 1.0)) = 0.0
        _ViewPitch ("Camera View Pitch Degrees", Float) = 0.0

        [Header(Convex Glass Optics and Bezel)]
        _Curvature ("Spherical Glass Curvature", Range(0.0, 0.25)) = 0.09
        _CornerRoundness ("Bezel Corner Roundness", Range(10.0, 60.0)) = 24.0
        _BezelSmoothness ("Bezel Edge Smoothness", Range(0.001, 0.05)) = 0.012
        _GlassThickness ("Glass Inner Thickness", Range(0.0, 0.06)) = 0.022
        _GlassReflection ("Glass Specular Reflection", Range(0.0, 0.25)) = 0.05
        _GlareDrift ("Glass Glare Drift", Range(0.0, 2.0)) = 1.0
        _SecondGlare ("Secondary Glare Intensity", Range(0.0, 1.0)) = 0.25
        _Grime ("Surface Dust and Grime", Range(0.0, 0.12)) = 0.045

        [Header(Phosphor and Electron Beam)]
        _ScanlineCount ("Scanline Count", Float) = 360.0
        _ScanlineDarkness ("Scanline Beam Gap Darkness", Range(0.0, 0.85)) = 0.42
        _BeamBloom ("Dynamic Beam Blooming", Range(0.0, 1.0)) = 0.65
        _PhosphorMask ("RGB Phosphor Mask Intensity", Range(0.0, 1.0)) = 0.38
        _ChromaSmear ("Horizontal Chroma Bleed", Range(0.0, 0.008)) = 0.0022

        [Header(CCTV Signal and Atmosphere)]
        _TapeRollNoise ("Tracking Roll Bar Intensity", Range(0.0, 0.15)) = 0.035
        _Flicker60Hz ("60Hz Electron Hum", Range(0.0, 0.05)) = 0.018
        _PowerBreath ("AC Power Voltage Breathing", Range(0.0, 0.03)) = 0.012
        _Interlace ("30Hz Interlace Field Dimming", Range(0.0, 0.18)) = 0.0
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

        [Header(HDR Bloom and Contact AO)]
        _BloomTex ("Bloom Texture", 2D) = "black" {}
        _BloomIntensity ("HDR Bloom Intensity", Range(0, 2.0)) = 0.62
        _BloomThreshold ("HDR Bloom Threshold", Range(0.2, 2.0)) = 0.72
        _AoStrength ("Screen-Space Contact AO Strength", Range(0, 1.5)) = 0.68
        _BlurSpread ("Kawase Blur Spread", Float) = 1.5
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        // Pass 0: Main Composite (Contact AO + HDR Bloom + ACES Tonemap -> 1965 CRT Monitor Optics)
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            sampler2D _BloomTex;
            sampler2D _CameraDepthTexture;

            float _BloomIntensity;
            float _AoStrength;

            float _PowerOn;
            float _PowerCollapse;
            float _PowerLineY;
            float _Afterglow;
            float _SyncLoss;
            float _ViewPitch;

            float _Curvature;
            float _CornerRoundness;
            float _BezelSmoothness;
            float _GlassThickness;
            float _GlassReflection;
            float _GlareDrift;
            float _SecondGlare;
            float _Grime;

            float _ScanlineCount;
            float _ScanlineDarkness;
            float _BeamBloom;
            float _PhosphorMask;
            float _ChromaSmear;

            float _TapeRollNoise;
            float _Flicker60Hz;
            float _PowerBreath;
            float _Interlace;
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

            // High frequency pseudo-random hash
            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            // Outer physical monitor housing: dark brushed metal, corner screws and small badge
            float3 HousingColor(float2 screenUV)
            {
                float grain = (Hash(screenUV * 160.0) - 0.5) * 0.008;
                float brush = sin(screenUV.y * 700.0) * 0.003;
                float3 base = float3(0.016, 0.018, 0.022) + grain + brush;

                // Four corner screws
                float2 p = abs(screenUV - 0.5);
                float2 screwPos = float2(0.47, 0.455);
                float dScrew = length(p - screwPos);
                if (dScrew < 0.012)
                {
                    float rim = smoothstep(0.012, 0.009, dScrew) * 0.022;
                    float2 sp = abs(p - screwPos);
                    float slot = (sp.x < 0.0018 && sp.y < 0.008) || (sp.y < 0.0018 && sp.x < 0.008) ? -0.015 : 0.0;
                    base += rim + slot;
                }

                // Bottom-right subtle metallic manufacturer badge block
                if (screenUV.x > 0.84 && screenUV.x < 0.95 && screenUV.y > 0.025 && screenUV.y < 0.045)
                {
                    base += float3(0.012, 0.015, 0.018);
                }

                return saturate(base);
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

                // Bezel Superellipse distance & mask
                float2 pAbs = abs((uv - 0.5) * 2.0);
                float dSuper = pow(pow(pAbs.x, _CornerRoundness) + pow(pAbs.y, _CornerRoundness), 1.0 / _CornerRoundness);
                float bezel = 1.0 - smoothstep(1.0 - _BezelSmoothness, 1.0, dSuper);

                float3 housing = HousingColor(i.uv);
                if (bezel <= 0.0001)
                {
                    return fixed4(housing, 1.0);
                }

                // 2. Vertical Hold Sync Loss (V-hold roll & horizontal skew)
                if (_SyncLoss > 0.001)
                {
                    uv.y = frac(uv.y + _Time.y * 1.65 * _SyncLoss);
                    uv.x += sin(uv.y * 50.0 + _Time.y * 30.0) * 0.025 * _SyncLoss;
                }

                // 3. Intermittent Static Glitch Burst & Horizontal Scanline Tear
                float glitchBand = 0.0;
                if (_GlitchBurstIntensity > 0.001)
                {
                    glitchBand = smoothstep(_GlitchLineHeight, 0.0, abs(uv.y - _GlitchLineY));
                    uv.x += glitchBand * _GlitchHorizontalShift * _GlitchBurstIntensity;
                }

                // Analog Line Jitter (only during active EMI glitch or sync loss so static 2K PBR stays razor-sharp)
                if (_GlitchBurstIntensity > 0.001 || _SyncLoss > 0.001)
                {
                    float jitterDrive = saturate(_GlitchBurstIntensity + _SyncLoss);
                    float twitch = (sin(uv.y * 280.0 + _Time.y * 35.0) > 0.985 ? 1.0 : 0.0) * 0.0012 * jitterDrive;
                    uv.x += twitch;
                }

                // 4. Vertical Scan Collapse (Beam squeezed to horizontal line)
                bool inActiveBeam = true;
                if (_PowerCollapse > 0.001)
                {
                    float vertSpan = max(0.0025, 1.0 - _PowerCollapse * 0.994);
                    float normY = (uv.y - _PowerLineY) / vertSpan;
                    if (abs(normY) > 0.5)
                    {
                        inActiveBeam = false;
                    }
                    else
                    {
                        uv.y = _PowerLineY + normY;
                    }
                }

                float3 col = float3(0.0, 0.0, 0.0);

                if (inActiveBeam)
                {
                    // 5. Radial Edge-Weighted Composite Chroma Smear (center stays razor sharp, corners show vintage CRT bleed)
                    float2 centered = (uv - 0.5) * 2.0;
                    float radialWeight = lerp(0.14, 1.0, saturate(dot(centered, centered) * 0.75));
                    float smearScale = (1.0 + _SyncLoss * 2.5) * radialWeight;
                    float2 hSmear = float2(_ChromaSmear * smearScale, 0.0);
                    float r = tex2D(_MainTex, uv + hSmear * 1.5).r;
                    float g = tex2D(_MainTex, uv).g;
                    float b = tex2D(_MainTex, uv - hSmear * 1.1).b;
                    col = max(float3(r, g, b), 0.0);

                    // 5b. Lightweight Depth-Based Screen-Space Contact AO (grounds benches, wall corners, stalls, baseboards)
                    if (_AoStrength > 0.001)
                    {
                        float centerZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
                        if (centerZ < 32.0)
                        {
                            float2 px = _MainTex_TexelSize.xy * clamp(2.8 / max(0.6, centerZ * 0.25), 1.0, 4.5);
                            float occ = 0.0;
                            static const float2 dirs[8] = {
                                float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1),
                                float2(0.707, 0.707), float2(-0.707, 0.707), float2(0.707, -0.707), float2(-0.707, -0.707)
                            };
                            [unroll]
                            for (int k = 0; k < 8; k++)
                            {
                                float sampleZ = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv + dirs[k] * px));
                                float dz = centerZ - sampleZ;
                                // Only occlude nearby crevices (0.04m .. 0.65m), ignore distant sky/silhouette jumps
                                float rangeWeight = smoothstep(0.75, 0.12, abs(dz));
                                occ += smoothstep(0.03, 0.28, dz) * rangeWeight;
                            }
                            float ao = 1.0 - saturate((occ * 0.125) * _AoStrength * 1.65);
                            col *= lerp(0.38, 1.0, ao);
                        }
                    }

                    // 5c. True Multi-Pass HDR Bloom Composite (before ACES so highlights bloom naturally like Dead Space / Prey)
                    float3 bloom = tex2D(_BloomTex, uv).rgb;
                    col += bloom * _BloomIntensity;

                    // 6. ACES Filmic Tonemapping, Contrast, Saturation & Cold Phosphor Tint (BEFORE CRT scanlines!)
                    float3 x = max(col, 0.0) * 1.12;
                    col = saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
                    col = saturate(((col - 0.5) * _Contrast) + 0.5);
                    float luma = dot(col, float3(0.299, 0.587, 0.114));
                    col = lerp(float3(luma, luma, luma), col, _Saturation);
                    col *= _ColdTint.rgb;

                    // 7. Intermittent Static Snow
                    if (_GlitchBurstIntensity > 0.001)
                    {
                        float staticSnow = Hash(uv * 18.0 + frac(_Time.y * 67.0));
                        float snowAmount = _GlitchBurstIntensity * (0.35 + 0.65 * glitchBand);
                        col = lerp(col, float3(staticSnow, staticSnow * 1.08, staticSnow * 0.96), snowAmount * 0.75);
                    }

                    // 8. Dynamic Scanlines with Beam Blooming (applied AFTER tonemapping for crisp vintage CRT look)
                    float scanPos = uv.y * _ScanlineCount;
                    float beam = sin(scanPos * 6.2831853) * 0.5 + 0.5;
                    float bloomGap = lerp(_ScanlineDarkness, _ScanlineDarkness * (1.0 - _BeamBloom), saturate(luma * 1.35));
                    float scanline = 1.0 - bloomGap * (1.0 - beam);
                    col *= scanline;

                    // 9. RGB Phosphor Aperture Grille Mask
                    float3 phosphor = PhosphorTriad(i.pos.x, _PhosphorMask);
                    col *= phosphor;

                    // Boost squeezed line intensity during collapse
                    if (_PowerCollapse > 0.001)
                    {
                        col *= lerp(1.0, 2.2, _PowerCollapse);
                    }
                }

                // 10. Thick Glass Inner Rim (dark band & edge fresnel)
                float glassRim = smoothstep(1.0 - _GlassThickness, 1.0, dSuper);
                col *= (1.0 - glassRim * 0.45);
                col += float3(0.08, 0.085, 0.08) * pow(glassRim, 4.0) * 0.55;

                // 11. Subtle Overhead CRT Tube Glass Glare (fixed UV y = 0.88 at top of screen, never washes out lower darks!)
                float2 glare1Pos = float2(0.54 + sin(_Time.y * 0.12) * 0.02 * _GlareDrift,
                                          0.88 + cos(_Time.y * 0.09) * 0.015 * _GlareDrift - _ViewPitch * 0.002);
                float glare1Dist = length((uv - glare1Pos) * float2(1.4, 2.8));
                float glare1 = smoothstep(0.32, 0.04, glare1Dist) * (_GlassReflection * 0.55);

                float2 glare2Pos = float2(0.18 - cos(_Time.y * 0.14) * 0.015 * _GlareDrift,
                                          0.82 + sin(_Time.y * 0.11) * 0.015 * _GlareDrift);
                float glare2Dist = length((uv - glare2Pos) * float2(1.8, 2.4));
                float glare2 = smoothstep(0.24, 0.03, glare2Dist) * (_GlassReflection * _SecondGlare * 0.45);

                float totalGlare = glare1 + glare2;
                col += float3(totalGlare * 0.88, totalGlare * 0.90, totalGlare * 0.86);

                // 12. Surface Dust & Grime
                if (_Grime > 0.001)
                {
                    float g1 = Hash(floor(uv * 160.0));
                    float g2 = Hash(floor(uv * 40.0 + 3.1));
                    float grimeMask = (g1 * 0.65 + g2 * 0.35) * _Grime;
                    float grimeVis = smoothstep(0.65, 1.0, dSuper) * 0.75 + totalGlare * 1.4;
                    col *= (1.0 - grimeMask * saturate(grimeVis));
                }

                // 13. 60Hz Power Hum, AC Voltage Breathing & Interlace Field Dimming
                float hum = 1.0 - _Flicker60Hz * sin(_Time.y * 120.0 * 3.14159265);
                float breath = 1.0 + (sin(_Time.y * 1.7) * 0.6 + sin(_Time.y * 2.57) * 0.4) * _PowerBreath;
                col *= hum * breath;

                if (_Interlace > 0.001)
                {
                    float field = fmod(floor(i.pos.y) + fmod(floor(_Time.y * 60.0), 2.0), 2.0);
                    col *= (1.0 - field * _Interlace);
                }

                // 14. Rolling Sync Bar & Black V-Hold Bar during Sync Loss
                float roll = frac(_Time.y * 0.07);
                float bandDist = abs(frac(uv.y - roll) - 0.5);
                float rollBand = smoothstep(0.035, 0.0, bandDist) * _TapeRollNoise;
                col += float3(rollBand, rollBand * 1.1, rollBand * 1.2);

                if (_SyncLoss > 0.001)
                {
                    float vHoldBar = smoothstep(0.045, 0.0, abs(frac(uv.y + 0.5) - 0.5));
                    col *= (1.0 - vHoldBar * 0.85 * _SyncLoss);
                }

                // 15. Edge Vignette & Analog Grain
                float2 centerDir = (uv - 0.5) * 2.0;
                float vigDist = dot(centerDir, centerDir) * 0.5;
                float vig = 1.0 - saturate(vigDist * _Vignette);
                col *= vig;

                // 1965 silver-halide luminance-weighted monochrome grain: strong archival texture in midtones/highlights while preserving deep black shadow anchors.
                float postLuma = dot(col, float3(0.299, 0.587, 0.114));
                float grainMask = smoothstep(0.015, 0.16, postLuma) * (1.0 - smoothstep(0.78, 1.0, postLuma) * 0.45);
                float grainWeight = lerp(0.14, 1.0, grainMask);
                float2 grainCoord = floor(i.pos.xy * 0.75) * 0.013 + frac(_Time.y * 23.7);
                float grainSample = (Hash(grainCoord) - 0.5) + (Hash(grainCoord * 1.73 + 11.3) - 0.5);
                col += grainSample * (_FilmGrain * 0.85 * grainWeight);

                // 16. Damage & Alarm Flash Overlays
                float activeFlash = _DamageFlash;
                if (activeFlash > 0.001)
                {
                    col = lerp(col, _DamageColor.rgb, activeFlash * (1.0 - vig * 0.6));
                }

                // 17. Beam Power Envelope Multiplier
                col *= _PowerOn;

                // 18. Phosphor Afterglow Residual Line
                if (_Afterglow > 0.001)
                {
                    float afterglowDist = abs(DistortSpherical(i.uv, _Curvature).y - _PowerLineY);
                    float afterglowLine = smoothstep(0.016, 0.0, afterglowDist) * _Afterglow;
                    col += float3(0.84, 0.88, 0.82) * afterglowLine * 1.7;
                }

                // 19. Bezel Outer Housing Blend
                col = lerp(housing, col, bezel);

                return fixed4(saturate(col), 1.0);
            }
            ENDCG
        }

        // Pass 1: HDR Bright-Pass Extraction for Multi-Pass Bloom
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragBright
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _BloomThreshold;

            half4 fragBright(v2f_img i) : SV_Target
            {
                half3 c = tex2D(_MainTex, i.uv).rgb;
                half br = max(c.r, max(c.g, c.b));
                half soft = clamp(br - _BloomThreshold + 0.25, 0.0, 0.5);
                soft = (soft * soft) / 1.0;
                half contrib = max(soft, br - _BloomThreshold) / max(br, 0.0001);
                return half4(c * saturate(contrib), 1.0);
            }
            ENDCG
        }

        // Pass 2: Dual-Filter Kawase Blur
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragBlur
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BlurSpread;

            half4 fragBlur(v2f_img i) : SV_Target
            {
                float2 d = _MainTex_TexelSize.xy * _BlurSpread;
                half3 sum = tex2D(_MainTex, i.uv).rgb * 0.25;
                sum += tex2D(_MainTex, i.uv + float2( d.x,  d.y)).rgb * 0.1875;
                sum += tex2D(_MainTex, i.uv + float2(-d.x,  d.y)).rgb * 0.1875;
                sum += tex2D(_MainTex, i.uv + float2( d.x, -d.y)).rgb * 0.1875;
                sum += tex2D(_MainTex, i.uv + float2(-d.x, -d.y)).rgb * 0.1875;
                return half4(sum, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
