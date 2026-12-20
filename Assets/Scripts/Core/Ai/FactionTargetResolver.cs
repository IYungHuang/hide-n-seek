using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>Engine-agnostic snapshot of an entity used by <see cref="FactionTargetResolver"/>.</summary>
    public readonly struct EcologyEntitySnapshot
    {
        public readonly int EntityId;
        public readonly EntityFaction Faction;
        public readonly RoomId Room;
        public readonly float PosX;
        public readonly float PosZ;
        public readonly float NoiseLevel;
        public readonly bool IsAlive;

        public EcologyEntitySnapshot(
            int entityId,
            EntityFaction faction,
            RoomId room,
            float posX,
            float posZ,
            float noiseLevel,
            bool isAlive = true)
        {
            EntityId = entityId;
            Faction = faction;
            Room = room;
            PosX = posX;
            PosZ = posZ;
            NoiseLevel = noiseLevel;
            IsAlive = isAlive;
        }

        public EcologyEntitySnapshot(
            int entityId,
            EntityFaction faction,
            float x,
            float z,
            RoomId room,
            float noiseLevel,
            bool isAlive = true)
            : this(entityId, faction, room, x, z, noiseLevel, isAlive)
        {
        }

        public float X => PosX;
        public float Z => PosZ;
    }

    /// <summary>Resolved behavioral action emitted by <see cref="FactionTargetResolver"/>.</summary>
    public enum EcologyDecisionKind
    {
        IdleOrPatrol = 0,
        Flee = 1,
        WarnSurvivor = 2,
        StalkTrace = 3,
        InvestigateSound = 4,
        ChaseAndAttack = 5,
        InfightingClash = 6
    }

    /// <summary>Resolved target and action for a single entity AI tick.</summary>
    public readonly struct EcologyTargetDecision
    {
        public readonly EcologyDecisionKind Kind;
        public readonly int TargetEntityId;
        public readonly EntityFaction TargetFaction;
        public readonly float TargetX;
        public readonly float TargetZ;
        public readonly float Distance;
        public readonly bool IsSoundTriggered;

        public bool HasTarget => TargetEntityId >= 0 && Kind != EcologyDecisionKind.IdleOrPatrol;

        public static EcologyTargetDecision None => new EcologyTargetDecision(
            EcologyDecisionKind.IdleOrPatrol,
            -1,
            EntityFaction.None,
            0f,
            0f,
            float.PositiveInfinity,
            false);

        public static EcologyTargetDecision Idle() => None;

        public EcologyTargetDecision(
            EcologyDecisionKind kind,
            int targetEntityId,
            EntityFaction targetFaction,
            float targetX,
            float targetZ,
            float distance,
            bool isSoundTriggered)
        {
            Kind = kind;
            TargetEntityId = targetEntityId;
            TargetFaction = targetFaction;
            TargetX = targetX;
            TargetZ = targetZ;
            Distance = distance;
            IsSoundTriggered = isSoundTriggered;
        }
    }

    /// <summary>
    /// Pure-C# multi-faction target resolver supporting fleeing, survivor warning,
    /// near-blind sound-only retaliation, territorial defense, stalking, and 3-way infighting.
    /// </summary>
    public static class FactionTargetResolver
    {
        public const float DangerCloseFleeDistance = 6.5f;
        public const float WarnSurvivorMaxDistance = 24f;
        public const float StalkFleeDistance = 4.5f;
        public const float StalkPreferredMinDistance = 5.0f;
        public const float TerritorialSoundRadiusMultiplier = 1.35f;

        public static EcologyTargetDecision Resolve(
            in EcologyEntitySnapshot self,
            in EntityEcologyProfile profile,
            IReadOnlyList<EcologyEntitySnapshot> others,
            Func<int, bool> hasLineOfSight = null)
        {
            if (!self.IsAlive || others == null || others.Count == 0)
            {
                return EcologyTargetDecision.None;
            }

            // 1. Evaluate flee threats (and F1-3 DivineDegraded survivor warning about nearby FacilityOni).
            float fleeAwarenessRange = Math.Max(profile.VisionRange, profile.HearingRange);
            bool hasThreat = false;
            EcologyEntitySnapshot closestThreat = default;
            float closestThreatDist = float.PositiveInfinity;
            bool closestThreatSoundOnly = false;

            bool hasNearbySurvivorForWarn = false;

            for (int i = 0; i < others.Count; i++)
            {
                EcologyEntitySnapshot other = others[i];
                if (!other.IsAlive || other.EntityId == self.EntityId)
                {
                    continue;
                }

                float dist = DistanceXZ(self, other);

                if (profile.WarnsSurvivorAboutOni && other.Faction == EntityFaction.Survivor)
                {
                    if (dist <= WarnSurvivorMaxDistance || HexDistance(self.Room, other.Room) <= 1)
                    {
                        hasNearbySurvivorForWarn = true;
                    }
                }

                if (!profile.ShouldFleeFrom(other.Faction) || dist > fleeAwarenessRange)
                {
                    continue;
                }

                bool los = CheckLos(hasLineOfSight, other.EntityId);
                bool seen = dist <= profile.VisionRange && los;
                bool heard = dist <= profile.HearingRange && other.NoiseLevel >= profile.HearingThreshold;
                bool dangerClose = dist < DangerCloseFleeDistance;
                bool heardOniWarningRange = profile.WarnsSurvivorAboutOni &&
                    other.Faction == EntityFaction.FacilityOni &&
                    dist <= profile.HearingRange &&
                    (heard || los);

                if (!seen && !heard && !dangerClose && !heardOniWarningRange)
                {
                    continue;
                }

                if (dist < closestThreatDist)
                {
                    hasThreat = true;
                    closestThreat = other;
                    closestThreatDist = dist;
                    closestThreatSoundOnly = !seen;
                }
            }

            if (hasThreat)
            {
                if (profile.WarnsSurvivorAboutOni &&
                    hasNearbySurvivorForWarn &&
                    closestThreat.Faction == EntityFaction.FacilityOni &&
                    closestThreatDist >= DangerCloseFleeDistance &&
                    closestThreatDist <= profile.HearingRange)
                {
                    return new EcologyTargetDecision(
                        EcologyDecisionKind.WarnSurvivor,
                        closestThreat.EntityId,
                        closestThreat.Faction,
                        closestThreat.PosX,
                        closestThreat.PosZ,
                        closestThreatDist,
                        closestThreatSoundOnly);
                }

                return new EcologyTargetDecision(
                    EcologyDecisionKind.Flee,
                    closestThreat.EntityId,
                    closestThreat.Faction,
                    closestThreat.PosX,
                    closestThreat.PosZ,
                    closestThreatDist,
                    closestThreatSoundOnly);
            }

            // 2. Mode-specific behavior when no flee threat overrides.
            switch (profile.AggressionMode)
            {
                case EcologyAggressionMode.FleeAndWarn:
                    return EcologyTargetDecision.None;

                case EcologyAggressionMode.StalkTrace:
                    return ResolveStalkTrace(in self, in profile, others, hasLineOfSight);

                case EcologyAggressionMode.PassiveSoundOnly:
                    return ResolvePassiveSoundOnly(in self, in profile, others);

                case EcologyAggressionMode.PassiveTerritorial:
                    return ResolvePassiveTerritorial(in self, in profile, others, hasLineOfSight);

                case EcologyAggressionMode.ActiveHunt:
                case EcologyAggressionMode.ApexHuntAll:
                    return ResolveHunt(in self, in profile, others, hasLineOfSight);

                default:
                    return EcologyTargetDecision.None;
            }
        }

        private static EcologyTargetDecision ResolveStalkTrace(
            in EcologyEntitySnapshot self,
            in EntityEcologyProfile profile,
            IReadOnlyList<EcologyEntitySnapshot> others,
            Func<int, bool> hasLineOfSight)
        {
            bool found = false;
            EcologyEntitySnapshot closestSurvivor = default;
            float closestDist = float.PositiveInfinity;

            for (int i = 0; i < others.Count; i++)
            {
                EcologyEntitySnapshot other = others[i];
                if (!other.IsAlive || other.EntityId == self.EntityId || other.Faction != EntityFaction.Survivor)
                {
                    continue;
                }

                float dist = DistanceXZ(self, other);
                if (dist > profile.VisionRange)
                {
                    continue;
                }

                if (dist >= StalkFleeDistance && !CheckLos(hasLineOfSight, other.EntityId))
                {
                    continue;
                }

                if (dist < closestDist)
                {
                    found = true;
                    closestSurvivor = other;
                    closestDist = dist;
                }
            }

            if (!found)
            {
                return EcologyTargetDecision.None;
            }

            if (closestDist < StalkFleeDistance)
            {
                return new EcologyTargetDecision(
                    EcologyDecisionKind.Flee,
                    closestSurvivor.EntityId,
                    closestSurvivor.Faction,
                    closestSurvivor.PosX,
                    closestSurvivor.PosZ,
                    closestDist,
                    false);
            }

            return new EcologyTargetDecision(
                EcologyDecisionKind.StalkTrace,
                closestSurvivor.EntityId,
                closestSurvivor.Faction,
                closestSurvivor.PosX,
                closestSurvivor.PosZ,
                closestDist,
                false);
        }

        private static EcologyTargetDecision ResolvePassiveSoundOnly(
            in EcologyEntitySnapshot self,
            in EntityEcologyProfile profile,
            IReadOnlyList<EcologyEntitySnapshot> others)
        {
            bool found = false;
            EcologyEntitySnapshot bestTarget = default;
            float bestDist = float.PositiveInfinity;
            float bestUrgency = float.NegativeInfinity;

            for (int i = 0; i < others.Count; i++)
            {
                EcologyEntitySnapshot other = others[i];
                if (!other.IsAlive || other.EntityId == self.EntityId)
                {
                    continue;
                }

                if (!profile.CanHostileTarget(other.Faction))
                {
                    continue;
                }

                // STRICT near-blind rule: ignore targets below HearingThreshold even right in front.
                if (other.NoiseLevel < profile.HearingThreshold)
                {
                    continue;
                }

                float dist = DistanceXZ(self, other);
                if (dist > profile.HearingRange)
                {
                    continue;
                }

                float urgency = (other.NoiseLevel - profile.HearingThreshold + 0.1f) / Math.Max(1f, dist);
                if (urgency > bestUrgency)
                {
                    found = true;
                    bestTarget = other;
                    bestDist = dist;
                    bestUrgency = urgency;
                }
            }

            if (!found)
            {
                return EcologyTargetDecision.None;
            }

            EcologyDecisionKind kind =
                (bestDist <= profile.HearingRange * 0.65f || bestTarget.NoiseLevel >= profile.HearingThreshold + 0.2f)
                    ? EcologyDecisionKind.ChaseAndAttack
                    : EcologyDecisionKind.InvestigateSound;

            return new EcologyTargetDecision(
                kind,
                bestTarget.EntityId,
                bestTarget.Faction,
                bestTarget.PosX,
                bestTarget.PosZ,
                bestDist,
                isSoundTriggered: true);
        }

        private static EcologyTargetDecision ResolvePassiveTerritorial(
            in EcologyEntitySnapshot self,
            in EntityEcologyProfile profile,
            IReadOnlyList<EcologyEntitySnapshot> others,
            Func<int, bool> hasLineOfSight)
        {
            float territorialSoundRadius = profile.TerritorialRadius * TerritorialSoundRadiusMultiplier;
            bool found = false;
            EcologyEntitySnapshot bestTarget = default;
            float bestDist = float.PositiveInfinity;
            bool bestSoundTriggered = false;

            for (int i = 0; i < others.Count; i++)
            {
                EcologyEntitySnapshot other = others[i];
                if (!other.IsAlive || other.EntityId == self.EntityId)
                {
                    continue;
                }

                if (!profile.CanHostileTarget(other.Faction))
                {
                    continue;
                }

                float dist = DistanceXZ(self, other);
                bool visualTrespass = dist <= profile.TerritorialRadius && CheckLos(hasLineOfSight, other.EntityId);
                bool loudTrespass = dist <= territorialSoundRadius && other.NoiseLevel >= profile.HearingThreshold;

                if (!visualTrespass && !loudTrespass)
                {
                    continue;
                }

                if (dist < bestDist)
                {
                    found = true;
                    bestTarget = other;
                    bestDist = dist;
                    bestSoundTriggered = !visualTrespass && loudTrespass;
                }
            }

            if (!found)
            {
                return EcologyTargetDecision.None;
            }

            return new EcologyTargetDecision(
                EcologyDecisionKind.ChaseAndAttack,
                bestTarget.EntityId,
                bestTarget.Faction,
                bestTarget.PosX,
                bestTarget.PosZ,
                bestDist,
                bestSoundTriggered);
        }

        private static EcologyTargetDecision ResolveHunt(
            in EcologyEntitySnapshot self,
            in EntityEcologyProfile profile,
            IReadOnlyList<EcologyEntitySnapshot> others,
            Func<int, bool> hasLineOfSight)
        {
            bool found = false;
            EcologyEntitySnapshot bestTarget = default;
            float bestDist = float.PositiveInfinity;
            float bestUrgency = float.NegativeInfinity;
            bool bestBySight = false;

            for (int i = 0; i < others.Count; i++)
            {
                EcologyEntitySnapshot other = others[i];
                if (!other.IsAlive || other.EntityId == self.EntityId)
                {
                    continue;
                }

                if (!profile.CanHostileTarget(other.Faction))
                {
                    continue;
                }

                float dist = DistanceXZ(self, other);
                bool bySight = profile.VisionWeight > 0.05f &&
                    dist <= profile.VisionRange &&
                    CheckLos(hasLineOfSight, other.EntityId);
                bool bySound = dist <= profile.HearingRange &&
                    other.NoiseLevel >= profile.HearingThreshold;

                if (!bySight && !bySound)
                {
                    continue;
                }

                float sightUrgency = bySight
                    ? profile.VisionWeight * (1.5f + Math.Max(0f, profile.VisionRange - dist) / Math.Max(1f, profile.VisionRange))
                    : 0f;
                float soundUrgency = bySound
                    ? (0.8f + other.NoiseLevel) * (1.0f + Math.Max(0f, profile.HearingRange - dist) / Math.Max(1f, profile.HearingRange))
                    : 0f;
                float urgency = Math.Max(sightUrgency, soundUrgency);

                if (urgency > bestUrgency)
                {
                    found = true;
                    bestTarget = other;
                    bestDist = dist;
                    bestUrgency = urgency;
                    bestBySight = bySight;
                }
            }

            if (!found)
            {
                return EcologyTargetDecision.None;
            }

            bool isInfighting =
                (self.Faction == EntityFaction.DivineDegraded && bestTarget.Faction == EntityFaction.FacilityOni) ||
                (self.Faction == EntityFaction.FacilityOni && bestTarget.Faction == EntityFaction.DivineDegraded && profile.Floor >= 9);

            EcologyDecisionKind kind;
            if (isInfighting)
            {
                kind = EcologyDecisionKind.InfightingClash;
            }
            else if (bestBySight || bestDist <= profile.HearingRange * 0.5f)
            {
                kind = EcologyDecisionKind.ChaseAndAttack;
            }
            else
            {
                kind = EcologyDecisionKind.InvestigateSound;
            }

            return new EcologyTargetDecision(
                kind,
                bestTarget.EntityId,
                bestTarget.Faction,
                bestTarget.PosX,
                bestTarget.PosZ,
                bestDist,
                isSoundTriggered: !bestBySight);
        }

        private static bool CheckLos(Func<int, bool> hasLineOfSight, int targetEntityId)
        {
            return hasLineOfSight == null || hasLineOfSight(targetEntityId);
        }

        private static float DistanceXZ(in EcologyEntitySnapshot a, in EcologyEntitySnapshot b)
        {
            double dx = b.PosX - a.PosX;
            double dz = b.PosZ - a.PosZ;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static int HexDistance(RoomId a, RoomId b)
        {
            int dq = a.Q - b.Q;
            int dr = a.R - b.R;
            return (Math.Abs(dq) + Math.Abs(dq + dr) + Math.Abs(dr)) / 2;
        }
    }
}
