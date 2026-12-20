namespace HideNSeek.Core
{
    /// <summary>
    /// Four vertical descent tiers spanning Floors 1..12 (docs/handoffs/2026-12-16-environment-12floor-architecture-spec.md §2).
    /// </summary>
    public enum DescentTier
    {
        ColdWarIndustrial = 0,  // F1-3
        ArchiveTransition = 1,  // F4-5
        DeepContainment = 2,    // F6-8
        InfernalAbyss = 3       // F9-12
    }

    /// <summary>
    /// Mutation stages for the constant SubterraneanChapel anchor across the 12-floor descent.
    /// </summary>
    public enum ChapelMutationStage
    {
        Stage1_Intact = 0,           // F1-3
        Stage2_DampTilted = 1,       // F4-5
        Stage2_5_MistyAnomalous = 2, // F6-8
        Stage3_CollapsedAbyss = 3    // F9-12
    }

    /// <summary>
    /// Immutable architectural and atmospheric descent profile for a given floor (1..12).
    /// Pure C# (no UnityEngine references).
    /// </summary>
    public readonly struct FloorDescentProfile
    {
        public const int MinFloor = 1;
        public const int MaxFloor = 12;

        public int Floor { get; }
        public DescentTier Tier { get; }
        public int VisualChapterIndex { get; }
        public ChapelMutationStage ChapelStage { get; }
        public float LampFaultChance { get; }
        public float AmbientDreadFactor { get; }
        public float DistantHorrorCueIntervalSeconds { get; }
        public float SteamBurstIntensity { get; }
        public bool ChapelHasColdMist { get; }
        public bool ChapelHasCollapsedRubble { get; }

        private FloorDescentProfile(
            int floor,
            DescentTier tier,
            int visualChapterIndex,
            ChapelMutationStage chapelStage,
            float lampFaultChance,
            float ambientDreadFactor,
            float distantHorrorCueIntervalSeconds,
            float steamBurstIntensity)
        {
            Floor = floor;
            Tier = tier;
            VisualChapterIndex = visualChapterIndex;
            ChapelStage = chapelStage;
            LampFaultChance = lampFaultChance;
            AmbientDreadFactor = ambientDreadFactor;
            DistantHorrorCueIntervalSeconds = distantHorrorCueIntervalSeconds;
            SteamBurstIntensity = steamBurstIntensity;
            ChapelHasColdMist = chapelStage == ChapelMutationStage.Stage2_5_MistyAnomalous
                || chapelStage == ChapelMutationStage.Stage3_CollapsedAbyss;
            ChapelHasCollapsedRubble = chapelStage == ChapelMutationStage.Stage3_CollapsedAbyss;
        }

        public static FloorDescentProfile ForFloor(int floor)
        {
            int clamped = floor < MinFloor ? MinFloor : (floor > MaxFloor ? MaxFloor : floor);
            float dread = (clamped - MinFloor) / (float)(MaxFloor - MinFloor);

            if (clamped <= 3)
            {
                return new FloorDescentProfile(
                    clamped,
                    DescentTier.ColdWarIndustrial,
                    visualChapterIndex: 0,
                    ChapelMutationStage.Stage1_Intact,
                    lampFaultChance: 0.22f,
                    ambientDreadFactor: dread,
                    distantHorrorCueIntervalSeconds: 42f,
                    steamBurstIntensity: 0.35f);
            }

            if (clamped <= 5)
            {
                return new FloorDescentProfile(
                    clamped,
                    DescentTier.ArchiveTransition,
                    visualChapterIndex: 1,
                    ChapelMutationStage.Stage2_DampTilted,
                    lampFaultChance: 0.38f,
                    ambientDreadFactor: dread,
                    distantHorrorCueIntervalSeconds: 30f,
                    steamBurstIntensity: 0.55f);
            }

            if (clamped <= 8)
            {
                return new FloorDescentProfile(
                    clamped,
                    DescentTier.DeepContainment,
                    visualChapterIndex: 2,
                    ChapelMutationStage.Stage2_5_MistyAnomalous,
                    lampFaultChance: 0.52f,
                    ambientDreadFactor: dread,
                    distantHorrorCueIntervalSeconds: 22f,
                    steamBurstIntensity: 0.75f);
            }

            return new FloorDescentProfile(
                clamped,
                DescentTier.InfernalAbyss,
                visualChapterIndex: 3,
                ChapelMutationStage.Stage3_CollapsedAbyss,
                lampFaultChance: 0.72f,
                ambientDreadFactor: dread,
                distantHorrorCueIntervalSeconds: 15f,
                steamBurstIntensity: 1.0f);
        }

        /// <summary>
        /// Returns a positive tier-specific weight multiplier for the given room archetype.
        /// SubterraneanChapel remains guaranteed as the architectural anchor on every floor (1..12).
        /// </summary>
        public float ArchetypeWeight(RoomArchetypeId archetype)
        {
            switch (Tier)
            {
                case DescentTier.ColdWarIndustrial:
                    switch (archetype)
                    {
                        case RoomArchetypeId.Utility: return 1.60f;
                        case RoomArchetypeId.SubterraneanLavatory: return 1.55f;
                        case RoomArchetypeId.FloodedPump: return 1.45f;
                        case RoomArchetypeId.VentilationAtrium: return 1.45f;
                        case RoomArchetypeId.DrillingTunnel: return 1.40f;
                        case RoomArchetypeId.CagedInspection: return 1.00f;
                        case RoomArchetypeId.SubterraneanChapel: return 1.00f;
                        case RoomArchetypeId.Observatory: return 0.85f;
                        case RoomArchetypeId.BlackoutSubstation: return 0.70f;
                        case RoomArchetypeId.QuarantineWard: return 0.65f;
                        default: return 1.00f;
                    }

                case DescentTier.ArchiveTransition:
                    switch (archetype)
                    {
                        case RoomArchetypeId.Observatory: return 1.65f;
                        case RoomArchetypeId.CagedInspection: return 1.45f;
                        case RoomArchetypeId.QuarantineWard: return 1.30f;
                        case RoomArchetypeId.Utility: return 1.25f;
                        case RoomArchetypeId.BlackoutSubstation: return 1.05f;
                        case RoomArchetypeId.VentilationAtrium: return 1.05f;
                        case RoomArchetypeId.SubterraneanChapel: return 1.00f;
                        case RoomArchetypeId.DrillingTunnel: return 0.95f;
                        case RoomArchetypeId.FloodedPump: return 0.95f;
                        case RoomArchetypeId.SubterraneanLavatory: return 0.90f;
                        default: return 1.00f;
                    }

                case DescentTier.DeepContainment:
                    switch (archetype)
                    {
                        case RoomArchetypeId.QuarantineWard: return 1.75f;
                        case RoomArchetypeId.BlackoutSubstation: return 1.55f;
                        case RoomArchetypeId.Observatory: return 1.45f;
                        case RoomArchetypeId.CagedInspection: return 1.40f;
                        case RoomArchetypeId.FloodedPump: return 1.05f;
                        case RoomArchetypeId.DrillingTunnel: return 1.00f;
                        case RoomArchetypeId.SubterraneanChapel: return 1.00f;
                        case RoomArchetypeId.VentilationAtrium: return 0.95f;
                        case RoomArchetypeId.Utility: return 0.75f;
                        case RoomArchetypeId.SubterraneanLavatory: return 0.65f;
                        default: return 1.00f;
                    }

                default: // DescentTier.InfernalAbyss
                    switch (archetype)
                    {
                        case RoomArchetypeId.BlackoutSubstation: return 1.75f;
                        case RoomArchetypeId.FloodedPump: return 1.70f;
                        case RoomArchetypeId.DrillingTunnel: return 1.65f;
                        case RoomArchetypeId.QuarantineWard: return 1.60f;
                        case RoomArchetypeId.SubterraneanChapel: return 1.10f;
                        case RoomArchetypeId.CagedInspection: return 1.05f;
                        case RoomArchetypeId.VentilationAtrium: return 0.85f;
                        case RoomArchetypeId.Observatory: return 0.80f;
                        case RoomArchetypeId.Utility: return 0.55f;
                        case RoomArchetypeId.SubterraneanLavatory: return 0.50f;
                        default: return 1.00f;
                    }
            }
        }
    }

    /// <summary>
    /// Convenience entry point for resolving 12-floor descent profiles.
    /// </summary>
    public static class FloorDescentPlanner
    {
        public static FloorDescentProfile ForFloor(int floor) => FloorDescentProfile.ForFloor(floor);
    }
}
