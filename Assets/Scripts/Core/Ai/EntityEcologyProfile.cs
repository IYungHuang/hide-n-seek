using System;

namespace HideNSeek.Core
{
    /// <summary>Bitmask of ecological factions inhabiting the 12-floor subterranean facility.</summary>
    [Flags]
    public enum EntityFaction
    {
        None = 0,
        Survivor = 1 << 0,
        FacilityOni = 1 << 1,
        DivineDegraded = 1 << 2,
        DegradedPatient = 1 << 3
    }

    /// <summary>High-level behavioral posture for an ecological entity on a given floor.</summary>
    public enum EcologyAggressionMode
    {
        FleeAndWarn = 0,
        StalkTrace = 1,
        PassiveSoundOnly = 2,
        PassiveTerritorial = 3,
        ActiveHunt = 4,
        ApexHuntAll = 5
    }

    /// <summary>Canonical 4K character identifiers bound to the 12-floor ecology roster.</summary>
    public enum EcologyCharacterId
    {
        MaleSurvivorBase_v1 = 0,
        TallNun_v1 = 1,
        DarkPriest_v1 = 2,
        HeavyMalePatient_v1 = 3,
        HeavyFemalePatient_v1 = 4
    }

    /// <summary>
    /// Pure-C# data-driven sensory and faction-relationship profile for an entity on floors 1..12.
    /// Captures the 4-stage subterranean degradation curve (F1-3, F4-5, F6-8, F9-12).
    /// </summary>
    public readonly struct EntityEcologyProfile
    {
        public const int MaxActiveEntitiesPerFloor = 6;
        public const float DistantThinkIntervalSeconds = 0.25f;
        public const int DistantRoomHopThreshold = 2;
        public const int MinFloor = 1;
        public const int MaxFloor = 12;

        public EntityFaction Faction { get; }
        public int Floor { get; }
        public EcologyAggressionMode AggressionMode { get; }
        public float VisionWeight { get; }
        public float VisionRange { get; }
        public float HearingThreshold { get; }
        public float HearingRange { get; }
        public EntityFaction CanTargetFactions { get; }
        public EntityFaction FleesFromFactions { get; }
        public bool WarnsSurvivorAboutOni { get; }
        public float MoveSpeedScale { get; }
        public float TerritorialRadius { get; }

        public EntityEcologyProfile(
            EntityFaction faction,
            int floor,
            EcologyAggressionMode aggressionMode,
            float visionWeight,
            float visionRange,
            float hearingThreshold,
            float hearingRange,
            EntityFaction canTargetFactions,
            EntityFaction fleesFromFactions,
            bool warnsSurvivorAboutOni,
            float moveSpeedScale,
            float territorialRadius)
        {
            Faction = faction;
            Floor = floor;
            AggressionMode = aggressionMode;
            VisionWeight = visionWeight;
            VisionRange = visionRange;
            HearingThreshold = hearingThreshold;
            HearingRange = hearingRange;
            CanTargetFactions = canTargetFactions;
            FleesFromFactions = fleesFromFactions;
            WarnsSurvivorAboutOni = warnsSurvivorAboutOni;
            MoveSpeedScale = moveSpeedScale;
            TerritorialRadius = territorialRadius;
        }

        public bool CanHostileTarget(EntityFaction other)
        {
            return other != EntityFaction.None && (CanTargetFactions & other) != 0;
        }

        public bool ShouldFleeFrom(EntityFaction other)
        {
            return other != EntityFaction.None && (FleesFromFactions & other) != 0;
        }

        /// <summary>Returns the recommended AI think interval for an entity at the given room-hop distance from the survivor.</summary>
        public static float GetThinkIntervalSeconds(int roomHopsFromSurvivor)
        {
            return roomHopsFromSurvivor > DistantRoomHopThreshold ? DistantThinkIntervalSeconds : 0f;
        }

        /// <summary>Resolves the ecological behavior profile for the specified faction and floor (clamped to 1..12).</summary>
        public static EntityEcologyProfile For(EntityFaction faction, int floor)
        {
            int clampedFloor = floor < MinFloor ? MinFloor : (floor > MaxFloor ? MaxFloor : floor);

            switch (faction)
            {
                case EntityFaction.FacilityOni:
                    return BuildFacilityOniProfile(clampedFloor);
                case EntityFaction.DivineDegraded:
                    return BuildDivineDegradedProfile(clampedFloor);
                case EntityFaction.DegradedPatient:
                    return BuildDegradedPatientProfile(clampedFloor);
                case EntityFaction.Survivor:
                    return new EntityEcologyProfile(
                        faction: EntityFaction.Survivor,
                        floor: clampedFloor,
                        aggressionMode: EcologyAggressionMode.FleeAndWarn,
                        visionWeight: 1.0f,
                        visionRange: 20f,
                        hearingThreshold: 0.25f,
                        hearingRange: 18f,
                        canTargetFactions: EntityFaction.None,
                        fleesFromFactions: EntityFaction.FacilityOni | EntityFaction.DivineDegraded | EntityFaction.DegradedPatient,
                        warnsSurvivorAboutOni: false,
                        moveSpeedScale: 1.0f,
                        territorialRadius: 0f);
                default:
                    return new EntityEcologyProfile(
                        faction: EntityFaction.None,
                        floor: clampedFloor,
                        aggressionMode: EcologyAggressionMode.FleeAndWarn,
                        visionWeight: 0f,
                        visionRange: 0f,
                        hearingThreshold: 1f,
                        hearingRange: 0f,
                        canTargetFactions: EntityFaction.None,
                        fleesFromFactions: EntityFaction.None,
                        warnsSurvivorAboutOni: false,
                        moveSpeedScale: 1.0f,
                        territorialRadius: 0f);
            }
        }

        private static EntityEcologyProfile BuildFacilityOniProfile(int floor)
        {
            if (floor <= 3)
            {
                return new EntityEcologyProfile(
                    faction: EntityFaction.FacilityOni,
                    floor: floor,
                    aggressionMode: EcologyAggressionMode.ActiveHunt,
                    visionWeight: 1.0f,
                    visionRange: 16f,
                    hearingThreshold: 0.35f,
                    hearingRange: 16f,
                    canTargetFactions: EntityFaction.Survivor | EntityFaction.DegradedPatient | EntityFaction.DivineDegraded,
                    fleesFromFactions: EntityFaction.None,
                    warnsSurvivorAboutOni: false,
                    moveSpeedScale: 0.92f,
                    territorialRadius: 0f);
            }

            if (floor <= 8)
            {
                return new EntityEcologyProfile(
                    faction: EntityFaction.FacilityOni,
                    floor: floor,
                    aggressionMode: EcologyAggressionMode.ActiveHunt,
                    visionWeight: 1.0f,
                    visionRange: 18f,
                    hearingThreshold: 0.28f,
                    hearingRange: 19f,
                    canTargetFactions: EntityFaction.Survivor | EntityFaction.DivineDegraded,
                    fleesFromFactions: EntityFaction.None,
                    warnsSurvivorAboutOni: false,
                    moveSpeedScale: 1.0f,
                    territorialRadius: 0f);
            }

            return new EntityEcologyProfile(
                faction: EntityFaction.FacilityOni,
                floor: floor,
                aggressionMode: EcologyAggressionMode.ApexHuntAll,
                visionWeight: 1.0f,
                visionRange: 20f,
                hearingThreshold: 0.20f,
                hearingRange: 22f,
                canTargetFactions: EntityFaction.Survivor | EntityFaction.DivineDegraded | EntityFaction.DegradedPatient,
                fleesFromFactions: EntityFaction.None,
                warnsSurvivorAboutOni: false,
                moveSpeedScale: 1.12f,
                territorialRadius: 0f);
        }

        private static EntityEcologyProfile BuildDivineDegradedProfile(int floor)
        {
            if (floor <= 3)
            {
                return new EntityEcologyProfile(
                    faction: EntityFaction.DivineDegraded,
                    floor: floor,
                    aggressionMode: EcologyAggressionMode.FleeAndWarn,
                    visionWeight: 1.0f,
                    visionRange: 14f,
                    hearingThreshold: 0.28f,
                    hearingRange: 18f,
                    canTargetFactions: EntityFaction.None,
                    fleesFromFactions: EntityFaction.FacilityOni,
                    warnsSurvivorAboutOni: true,
                    moveSpeedScale: 0.85f,
                    territorialRadius: 0f);
            }

            if (floor <= 5)
            {
                return new EntityEcologyProfile(
                    faction: EntityFaction.DivineDegraded,
                    floor: floor,
                    aggressionMode: EcologyAggressionMode.StalkTrace,
                    visionWeight: 1.0f,
                    visionRange: 15f,
                    hearingThreshold: 0.30f,
                    hearingRange: 16f,
                    canTargetFactions: EntityFaction.None,
                    fleesFromFactions: EntityFaction.FacilityOni,
                    warnsSurvivorAboutOni: false,
                    moveSpeedScale: 0.88f,
                    territorialRadius: 0f);
            }

            if (floor <= 8)
            {
                return new EntityEcologyProfile(
                    faction: EntityFaction.DivineDegraded,
                    floor: floor,
                    aggressionMode: EcologyAggressionMode.PassiveTerritorial,
                    visionWeight: 1.0f,
                    visionRange: 13f,
                    hearingThreshold: 0.32f,
                    hearingRange: 15f,
                    canTargetFactions: EntityFaction.Survivor,
                    fleesFromFactions: EntityFaction.None,
                    warnsSurvivorAboutOni: false,
                    moveSpeedScale: 0.96f,
                    territorialRadius: 6.5f);
            }

            return new EntityEcologyProfile(
                faction: EntityFaction.DivineDegraded,
                floor: floor,
                aggressionMode: EcologyAggressionMode.ApexHuntAll,
                visionWeight: 1.0f,
                visionRange: 19f,
                hearingThreshold: 0.22f,
                hearingRange: 20f,
                canTargetFactions: EntityFaction.Survivor | EntityFaction.FacilityOni,
                fleesFromFactions: EntityFaction.None,
                warnsSurvivorAboutOni: false,
                moveSpeedScale: 1.10f,
                territorialRadius: 0f);
        }

        private static EntityEcologyProfile BuildDegradedPatientProfile(int floor)
        {
            if (floor <= 3)
            {
                return new EntityEcologyProfile(
                    faction: EntityFaction.DegradedPatient,
                    floor: floor,
                    aggressionMode: EcologyAggressionMode.FleeAndWarn,
                    visionWeight: 1.0f,
                    visionRange: 11f,
                    hearingThreshold: 0.35f,
                    hearingRange: 14f,
                    canTargetFactions: EntityFaction.None,
                    fleesFromFactions: EntityFaction.FacilityOni,
                    warnsSurvivorAboutOni: false,
                    moveSpeedScale: 0.82f,
                    territorialRadius: 0f);
            }

            if (floor <= 5)
            {
                return new EntityEcologyProfile(
                    faction: EntityFaction.DegradedPatient,
                    floor: floor,
                    aggressionMode: EcologyAggressionMode.PassiveSoundOnly,
                    visionWeight: 0.05f,
                    visionRange: 4f,
                    hearingThreshold: 0.34f,
                    hearingRange: 14f,
                    canTargetFactions: EntityFaction.Survivor,
                    fleesFromFactions: EntityFaction.None,
                    warnsSurvivorAboutOni: false,
                    moveSpeedScale: 0.90f,
                    territorialRadius: 0f);
            }

            if (floor <= 8)
            {
                return new EntityEcologyProfile(
                    faction: EntityFaction.DegradedPatient,
                    floor: floor,
                    aggressionMode: EcologyAggressionMode.PassiveSoundOnly,
                    visionWeight: 0.05f,
                    visionRange: 4f,
                    hearingThreshold: 0.26f,
                    hearingRange: 18f,
                    canTargetFactions: EntityFaction.Survivor,
                    fleesFromFactions: EntityFaction.None,
                    warnsSurvivorAboutOni: false,
                    moveSpeedScale: 0.98f,
                    territorialRadius: 0f);
            }

            return new EntityEcologyProfile(
                faction: EntityFaction.DegradedPatient,
                floor: floor,
                aggressionMode: EcologyAggressionMode.PassiveSoundOnly,
                visionWeight: 0.05f,
                visionRange: 4f,
                hearingThreshold: 0.20f,
                hearingRange: 22f,
                canTargetFactions: EntityFaction.Survivor | EntityFaction.FacilityOni | EntityFaction.DivineDegraded,
                fleesFromFactions: EntityFaction.None,
                warnsSurvivorAboutOni: false,
                moveSpeedScale: 1.06f,
                territorialRadius: 0f);
        }
    }
}
