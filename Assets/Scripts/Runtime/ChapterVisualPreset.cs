using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Four narrative visual eras across the full game progression:
    /// Ch1 (1965 Archival) -> Ch2 (1978 Cold War) -> Ch3 (Modern Containment) -> Ch4 (Infernal Abyss).
    /// </summary>
    public enum ChapterThemeId
    {
        Chapter1_Archival1965 = 1,
        Chapter2_ColdWar1978 = 2,
        Chapter3_ModernContainment = 3,
        Chapter4_InfernalAbyss = 4
    }

    public struct ChapterVisualProfile
    {
        public ChapterThemeId Id;
        public string TapeLabel;
        public string EraSubtitle;

        // Ambient & Fog (Linear color space)
        public Color AmbientLight;
        public Color FogColor;
        public float FogDensity;
        public Color BaseLampColor;

        // RetroIndustrialCameraEffect post-process tuning
        public float Saturation;
        public float Contrast;
        public Color ColorTint;
        public float Vignette;
        public float FilmGrain;
        public float PhosphorMask;
        public float ScanlineDarkness;
        public float GlassReflection;
        public float BloomThreshold;
        public float BloomIntensity;
        public float EmissiveBoost;
    }

    /// <summary>
    /// Central data-driven visual palette per chapter so lighting, fog, and CRT/film grading
    /// evolve smoothly from 1965 archival horror toward modern containment and finally Chapter 4 Infernal.
    /// </summary>
    public static class ChapterVisualPreset
    {
        public static ChapterThemeId ActiveChapter = ChapterThemeId.Chapter1_Archival1965;

        public static ChapterVisualProfile Current => For(ActiveChapter);

        /// <summary>
        /// Maps a 12-floor descent index to its narrative CRT visual era,
        /// aligned with <see cref="Core.FloorDescentProfile.VisualChapterIndex"/>.
        /// </summary>
        public static ChapterThemeId ForFloor(int floor)
        {
            if (floor <= 3)
            {
                return ChapterThemeId.Chapter1_Archival1965;
            }

            if (floor <= 5)
            {
                return ChapterThemeId.Chapter2_ColdWar1978;
            }

            if (floor <= 8)
            {
                return ChapterThemeId.Chapter3_ModernContainment;
            }

            return ChapterThemeId.Chapter4_InfernalAbyss;
        }

        public static ChapterVisualProfile For(ChapterThemeId chapter)
        {
            switch (chapter)
            {
                case ChapterThemeId.Chapter2_ColdWar1978:
                    return new ChapterVisualProfile
                    {
                        Id = ChapterThemeId.Chapter2_ColdWar1978,
                        TapeLabel = "TAPE-02  1978-11-03",
                        EraSubtitle = "1978 COLD WAR MONITOR",
                        AmbientLight = new Color(0.16f, 0.20f, 0.21f),
                        FogColor = new Color(0.014f, 0.019f, 0.021f),
                        FogDensity = 0.028f,
                        BaseLampColor = new Color(0.95f, 0.96f, 0.86f),
                        Saturation = 0.72f,
                        Contrast = 1.15f,
                        ColorTint = new Color(0.94f, 0.98f, 0.96f, 1f),
                        Vignette = 0.44f,
                        FilmGrain = 0.024f,
                        PhosphorMask = 0.11f,
                        ScanlineDarkness = 0.18f,
                        GlassReflection = 0.018f,
                        BloomThreshold = 0.90f,
                        BloomIntensity = 0.44f,
                        EmissiveBoost = 1.08f
                    };

                case ChapterThemeId.Chapter3_ModernContainment:
                    return new ChapterVisualProfile
                    {
                        Id = ChapterThemeId.Chapter3_ModernContainment,
                        TapeLabel = "CAM-03  2019-08-17",
                        EraSubtitle = "2019 CONTAINMENT FEED",
                        AmbientLight = new Color(0.20f, 0.25f, 0.31f),
                        FogColor = new Color(0.013f, 0.020f, 0.030f),
                        FogDensity = 0.024f,
                        BaseLampColor = new Color(0.88f, 0.94f, 1.00f),
                        Saturation = 0.88f,
                        Contrast = 1.12f,
                        ColorTint = new Color(0.96f, 0.99f, 1.02f, 1f),
                        Vignette = 0.36f,
                        FilmGrain = 0.012f,
                        PhosphorMask = 0.06f,
                        ScanlineDarkness = 0.08f,
                        GlassReflection = 0.022f,
                        BloomThreshold = 0.82f,
                        BloomIntensity = 0.52f,
                        EmissiveBoost = 1.15f
                    };

                case ChapterThemeId.Chapter4_InfernalAbyss:
                    return new ChapterVisualProfile
                    {
                        Id = ChapterThemeId.Chapter4_InfernalAbyss,
                        TapeLabel = "ERR-04  --:--:--",
                        EraSubtitle = "SIGNAL DEGRADATION // ABYSS",
                        AmbientLight = new Color(0.22f, 0.09f, 0.07f),
                        FogColor = new Color(0.028f, 0.008f, 0.006f),
                        FogDensity = 0.032f,
                        BaseLampColor = new Color(1.00f, 0.44f, 0.16f),
                        Saturation = 0.84f,
                        Contrast = 1.24f,
                        ColorTint = new Color(1.04f, 0.90f, 0.86f, 1f),
                        Vignette = 0.56f,
                        FilmGrain = 0.038f,
                        PhosphorMask = 0.10f,
                        ScanlineDarkness = 0.24f,
                        GlassReflection = 0.016f,
                        BloomThreshold = 0.72f,
                        BloomIntensity = 0.68f,
                        EmissiveBoost = 1.25f
                    };

                case ChapterThemeId.Chapter1_Archival1965:
                default:
                    // Matches v00_opening.mp4, f01_observatory_1965.mp4, f02_sensor17_face.mp4, f03_drilling_1957.mp4:
                    // Desaturated olive-graphite archival tape, heavy vignette & analog grain, isolated 3900K overhead bulbs,
                    // subtle halation instead of sci-fi neon Bloom.
                    return new ChapterVisualProfile
                    {
                        Id = ChapterThemeId.Chapter1_Archival1965,
                        TapeLabel = "TAPE-01  1965-04-12",
                        EraSubtitle = "1965 ARCHIVAL TAPE",
                        AmbientLight = new Color(0.24f, 0.26f, 0.24f), // Balanced 1965 archival shadow anchors: deep mood without crushing unlit walls to black
                        FogColor = new Color(0.017f, 0.020f, 0.018f),
                        FogDensity = 0.018f,
                        BaseLampColor = new Color(1.00f, 0.90f, 0.74f), // 3900K dirty-warm industrial bulb / aged fluorescent
                        Saturation = 0.68f,
                        Contrast = 1.11f,
                        ColorTint = new Color(0.95f, 0.98f, 0.93f, 1f), // Subtle olive-graphite archival tint
                        Vignette = 0.30f,
                        FilmGrain = 0.032f, // Preserves strong 1965 analog silver-halide grain (evolves cleaner in Ch2 -> Ch3)
                        PhosphorMask = 0.14f,
                        ScanlineDarkness = 0.22f,
                        GlassReflection = 0.014f,
                        BloomThreshold = 1.02f,
                        BloomIntensity = 0.36f,
                        EmissiveBoost = 1.10f
                    };
            }
        }
    }
}
