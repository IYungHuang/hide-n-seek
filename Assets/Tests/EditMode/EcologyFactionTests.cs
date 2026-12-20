using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class EcologyFactionTests
    {
        [Test]
        public void ProfileConstantsMatchPerformanceBudget()
        {
            Assert.AreEqual(6, EntityEcologyProfile.MaxActiveEntitiesPerFloor);
            Assert.AreEqual(0.25f, EntityEcologyProfile.DistantThinkIntervalSeconds, 1e-5f);
            Assert.AreEqual(2, EntityEcologyProfile.DistantRoomHopThreshold);
            Assert.AreEqual(0f, EntityEcologyProfile.GetThinkIntervalSeconds(2), 1e-5f);
            Assert.AreEqual(0.25f, EntityEcologyProfile.GetThinkIntervalSeconds(3), 1e-5f);
        }

        [Test]
        public void AllTwelveFloorsAndFourFactionsSatisfyProfileInvariants()
        {
            EntityFaction[] factions =
            {
                EntityFaction.Survivor,
                EntityFaction.FacilityOni,
                EntityFaction.DivineDegraded,
                EntityFaction.DegradedPatient
            };

            for (int floor = 1; floor <= 12; floor++)
            {
                foreach (EntityFaction faction in factions)
                {
                    EntityEcologyProfile p = EntityEcologyProfile.For(faction, floor);
                    Assert.AreEqual(faction, p.Faction);
                    Assert.AreEqual(floor, p.Floor);
                    Assert.Greater(p.MoveSpeedScale, 0f);
                    Assert.GreaterOrEqual(p.VisionWeight, 0f);
                    Assert.LessOrEqual(p.VisionWeight, 1f);
                    Assert.GreaterOrEqual(p.HearingThreshold, 0f);
                    Assert.Greater(p.HearingRange, 0f);
                    Assert.IsFalse(p.CanHostileTarget(EntityFaction.None));
                    Assert.IsFalse(p.ShouldFleeFrom(EntityFaction.None));
                }
            }

            // Floor clamping checks.
            Assert.AreEqual(1, EntityEcologyProfile.For(EntityFaction.FacilityOni, -3).Floor);
            Assert.AreEqual(12, EntityEcologyProfile.For(EntityFaction.FacilityOni, 99).Floor);
        }

        [Test]
        public void FacilityOniDegradationProgressionMatchesSpec()
        {
            EntityEcologyProfile f1 = EntityEcologyProfile.For(EntityFaction.FacilityOni, 1);
            Assert.AreEqual(EcologyAggressionMode.ActiveHunt, f1.AggressionMode);
            Assert.IsTrue(f1.CanHostileTarget(EntityFaction.Survivor));
            Assert.IsTrue(f1.CanHostileTarget(EntityFaction.DegradedPatient));
            Assert.IsTrue(f1.CanHostileTarget(EntityFaction.DivineDegraded));
            Assert.AreEqual(16f, f1.VisionRange, 1e-4f);
            Assert.AreEqual(0.35f, f1.HearingThreshold, 1e-4f);
            Assert.AreEqual(16f, f1.HearingRange, 1e-4f);
            Assert.AreEqual(0.92f, f1.MoveSpeedScale, 1e-4f);

            EntityEcologyProfile f6 = EntityEcologyProfile.For(EntityFaction.FacilityOni, 6);
            Assert.AreEqual(EcologyAggressionMode.ActiveHunt, f6.AggressionMode);
            Assert.IsTrue(f6.CanHostileTarget(EntityFaction.Survivor));
            Assert.IsTrue(f6.CanHostileTarget(EntityFaction.DivineDegraded));
            Assert.IsFalse(f6.CanHostileTarget(EntityFaction.DegradedPatient));
            Assert.AreEqual(18f, f6.VisionRange, 1e-4f);
            Assert.AreEqual(0.28f, f6.HearingThreshold, 1e-4f);
            Assert.AreEqual(19f, f6.HearingRange, 1e-4f);
            Assert.AreEqual(1.0f, f6.MoveSpeedScale, 1e-4f);

            EntityEcologyProfile f10 = EntityEcologyProfile.For(EntityFaction.FacilityOni, 10);
            Assert.AreEqual(EcologyAggressionMode.ApexHuntAll, f10.AggressionMode);
            Assert.IsTrue(f10.CanHostileTarget(EntityFaction.Survivor));
            Assert.IsTrue(f10.CanHostileTarget(EntityFaction.DivineDegraded));
            Assert.IsTrue(f10.CanHostileTarget(EntityFaction.DegradedPatient));
            Assert.AreEqual(20f, f10.VisionRange, 1e-4f);
            Assert.AreEqual(0.20f, f10.HearingThreshold, 1e-4f);
            Assert.AreEqual(22f, f10.HearingRange, 1e-4f);
            Assert.AreEqual(1.12f, f10.MoveSpeedScale, 1e-4f);
        }

        [Test]
        public void DivineDegradedDegradationProgressionMatchesSpec()
        {
            EntityEcologyProfile f2 = EntityEcologyProfile.For(EntityFaction.DivineDegraded, 2);
            Assert.AreEqual(EcologyAggressionMode.FleeAndWarn, f2.AggressionMode);
            Assert.AreEqual(EntityFaction.None, f2.CanTargetFactions);
            Assert.IsTrue(f2.ShouldFleeFrom(EntityFaction.FacilityOni));
            Assert.IsTrue(f2.WarnsSurvivorAboutOni);

            EntityEcologyProfile f4 = EntityEcologyProfile.For(EntityFaction.DivineDegraded, 4);
            Assert.AreEqual(EcologyAggressionMode.StalkTrace, f4.AggressionMode);
            Assert.AreEqual(EntityFaction.None, f4.CanTargetFactions);
            Assert.IsTrue(f4.ShouldFleeFrom(EntityFaction.FacilityOni));
            Assert.IsFalse(f4.WarnsSurvivorAboutOni);

            EntityEcologyProfile f7 = EntityEcologyProfile.For(EntityFaction.DivineDegraded, 7);
            Assert.AreEqual(EcologyAggressionMode.PassiveTerritorial, f7.AggressionMode);
            Assert.IsTrue(f7.CanHostileTarget(EntityFaction.Survivor));
            Assert.IsFalse(f7.CanHostileTarget(EntityFaction.FacilityOni));
            Assert.AreEqual(EntityFaction.None, f7.FleesFromFactions);
            Assert.AreEqual(6.5f, f7.TerritorialRadius, 1e-4f);

            EntityEcologyProfile f11 = EntityEcologyProfile.For(EntityFaction.DivineDegraded, 11);
            Assert.AreEqual(EcologyAggressionMode.ApexHuntAll, f11.AggressionMode);
            Assert.IsTrue(f11.CanHostileTarget(EntityFaction.Survivor));
            Assert.IsTrue(f11.CanHostileTarget(EntityFaction.FacilityOni));
            Assert.AreEqual(EntityFaction.None, f11.FleesFromFactions);
        }

        [Test]
        public void DegradedPatientDegradationProgressionMatchesSpec()
        {
            EntityEcologyProfile f1 = EntityEcologyProfile.For(EntityFaction.DegradedPatient, 1);
            Assert.AreEqual(EcologyAggressionMode.FleeAndWarn, f1.AggressionMode);
            Assert.IsFalse(f1.WarnsSurvivorAboutOni);
            Assert.AreEqual(EntityFaction.None, f1.CanTargetFactions);
            Assert.IsTrue(f1.ShouldFleeFrom(EntityFaction.FacilityOni));

            for (int floor = 4; floor <= 12; floor++)
            {
                EntityEcologyProfile p = EntityEcologyProfile.For(EntityFaction.DegradedPatient, floor);
                Assert.AreEqual(EcologyAggressionMode.PassiveSoundOnly, p.AggressionMode);
                Assert.AreEqual(0.05f, p.VisionWeight, 1e-4f);
                Assert.IsTrue(p.CanHostileTarget(EntityFaction.Survivor));
            }

            EntityEcologyProfile f4 = EntityEcologyProfile.For(EntityFaction.DegradedPatient, 4);
            EntityEcologyProfile f7 = EntityEcologyProfile.For(EntityFaction.DegradedPatient, 7);
            EntityEcologyProfile f10 = EntityEcologyProfile.For(EntityFaction.DegradedPatient, 10);
            Assert.Greater(f4.HearingThreshold, f7.HearingThreshold);
            Assert.Greater(f7.HearingThreshold, f10.HearingThreshold);
            Assert.IsTrue(f10.CanHostileTarget(EntityFaction.FacilityOni));
            Assert.IsTrue(f10.CanHostileTarget(EntityFaction.DivineDegraded));
        }

        [Test]
        public void Floor1To3FacilityOniHuntsSurvivorsPatientsAndChurch()
        {
            EntityEcologyProfile oniProfile = EntityEcologyProfile.For(EntityFaction.FacilityOni, 2);
            var oni = new EcologyEntitySnapshot(1, EntityFaction.FacilityOni, new RoomId(0, 0), 0f, 0f, 0.5f);

            var patient = new EcologyEntitySnapshot(2, EntityFaction.DegradedPatient, new RoomId(0, 0), 6f, 0f, 0.2f);
            EcologyTargetDecision dPatient = FactionTargetResolver.Resolve(in oni, in oniProfile, new[] { patient });
            Assert.AreEqual(EcologyDecisionKind.ChaseAndAttack, dPatient.Kind);
            Assert.AreEqual(2, dPatient.TargetEntityId);

            var nun = new EcologyEntitySnapshot(3, EntityFaction.DivineDegraded, new RoomId(0, 0), 7f, 0f, 0.2f);
            EcologyTargetDecision dNun = FactionTargetResolver.Resolve(in oni, in oniProfile, new[] { nun });
            Assert.AreEqual(EcologyDecisionKind.ChaseAndAttack, dNun.Kind);
            Assert.AreEqual(3, dNun.TargetEntityId);

            var survivor = new EcologyEntitySnapshot(4, EntityFaction.Survivor, new RoomId(0, 0), 5f, 0f, 0.2f);
            EcologyTargetDecision dSurvivor = FactionTargetResolver.Resolve(in oni, in oniProfile, new[] { survivor });
            Assert.AreEqual(EcologyDecisionKind.ChaseAndAttack, dSurvivor.Kind);
            Assert.AreEqual(4, dSurvivor.TargetEntityId);
        }

        [Test]
        public void Floor1To3DivineDegradedWarnsSurvivorThenFleesWhenOniClosesIn()
        {
            EntityEcologyProfile nunProfile = EntityEcologyProfile.For(EntityFaction.DivineDegraded, 1);
            var nun = new EcologyEntitySnapshot(10, EntityFaction.DivineDegraded, new RoomId(0, 0), 0f, 0f, 0.1f);
            var survivor = new EcologyEntitySnapshot(1, EntityFaction.Survivor, new RoomId(1, 0), 12f, 0f, 0.15f);

            // Oni at 10m (>= 6.5m, <= 18m HearingRange) -> WarnSurvivor pointing at Oni.
            var oniMid = new EcologyEntitySnapshot(2, EntityFaction.FacilityOni, new RoomId(-1, 0), -10f, 0f, 0.45f);
            EcologyTargetDecision warn = FactionTargetResolver.Resolve(in nun, in nunProfile, new[] { survivor, oniMid });
            Assert.AreEqual(EcologyDecisionKind.WarnSurvivor, warn.Kind);
            Assert.AreEqual(2, warn.TargetEntityId);
            Assert.AreEqual(EntityFaction.FacilityOni, warn.TargetFaction);
            Assert.AreEqual(-10f, warn.TargetX, 1e-4f);

            // Oni closes in to 4.5m (< 6.5m) -> Flee wins over WarnSurvivor.
            var oniClose = new EcologyEntitySnapshot(2, EntityFaction.FacilityOni, new RoomId(0, 0), -4.5f, 0f, 0.45f);
            EcologyTargetDecision flee = FactionTargetResolver.Resolve(in nun, in nunProfile, new[] { survivor, oniClose });
            Assert.AreEqual(EcologyDecisionKind.Flee, flee.Kind);
            Assert.AreEqual(2, flee.TargetEntityId);
        }

        [Test]
        public void Floor4To5DivineDegradedStalksAtRangeAndFleesWhenApproached()
        {
            EntityEcologyProfile priestProfile = EntityEcologyProfile.For(EntityFaction.DivineDegraded, 4);
            var priest = new EcologyEntitySnapshot(10, EntityFaction.DivineDegraded, new RoomId(0, 0), 0f, 0f, 0.1f);

            var farSurvivor = new EcologyEntitySnapshot(1, EntityFaction.Survivor, new RoomId(0, 0), 10f, 0f, 0.1f);
            EcologyTargetDecision stalk = FactionTargetResolver.Resolve(in priest, in priestProfile, new[] { farSurvivor });
            Assert.AreEqual(EcologyDecisionKind.StalkTrace, stalk.Kind);
            Assert.AreEqual(1, stalk.TargetEntityId);

            var closeSurvivor = new EcologyEntitySnapshot(1, EntityFaction.Survivor, new RoomId(0, 0), 3.0f, 0f, 0.1f);
            EcologyTargetDecision flee = FactionTargetResolver.Resolve(in priest, in priestProfile, new[] { closeSurvivor });
            Assert.AreEqual(EcologyDecisionKind.Flee, flee.Kind);
            Assert.AreEqual(1, flee.TargetEntityId);
        }

        [Test]
        public void Floor4To12DegradedPatientIgnoresQuietCrouchAndRetaliatesOnLoudNoise()
        {
            for (int floor = 4; floor <= 12; floor++)
            {
                EntityEcologyProfile patientProfile = EntityEcologyProfile.For(EntityFaction.DegradedPatient, floor);
                var patient = new EcologyEntitySnapshot(20, EntityFaction.DegradedPatient, new RoomId(0, 0), 0f, 0f, 0.1f);

                // Quiet crouching survivor right in front (1.2m away, NoiseLevel = 0.12f) -> strictly ignored!
                var quietSurvivor = new EcologyEntitySnapshot(1, EntityFaction.Survivor, new RoomId(0, 0), 1.2f, 0f, 0.12f);
                EcologyTargetDecision ignored = FactionTargetResolver.Resolve(
                    in patient,
                    in patientProfile,
                    new[] { quietSurvivor },
                    hasLineOfSight: _ => true);
                Assert.AreEqual(EcologyDecisionKind.IdleOrPatrol, ignored.Kind, $"Floor {floor} should ignore quiet crouch");
                Assert.IsFalse(ignored.HasTarget);

                // Loud running/door noise (NoiseLevel = 0.65f) -> immediate sound-triggered retaliation!
                var loudSurvivor = new EcologyEntitySnapshot(1, EntityFaction.Survivor, new RoomId(0, 0), 6.0f, 0f, 0.65f);
                EcologyTargetDecision attack = FactionTargetResolver.Resolve(
                    in patient,
                    in patientProfile,
                    new[] { loudSurvivor },
                    hasLineOfSight: _ => false);
                Assert.AreEqual(EcologyDecisionKind.ChaseAndAttack, attack.Kind, $"Floor {floor} should attack on loud noise");
                Assert.AreEqual(1, attack.TargetEntityId);
                Assert.IsTrue(attack.IsSoundTriggered);
            }
        }

        [Test]
        public void Floor6To8DivineDegradedIsPassiveTerritorial()
        {
            EntityEcologyProfile nunProfile = EntityEcologyProfile.For(EntityFaction.DivineDegraded, 7);
            var nun = new EcologyEntitySnapshot(11, EntityFaction.DivineDegraded, new RoomId(0, 0), 0f, 0f, 0.1f);

            // Distant quiet survivor outside TerritorialRadius (6.5f) -> ignored.
            var distantSurvivor = new EcologyEntitySnapshot(1, EntityFaction.Survivor, new RoomId(0, 0), 10f, 0f, 0.15f);
            EcologyTargetDecision ignored = FactionTargetResolver.Resolve(in nun, in nunProfile, new[] { distantSurvivor });
            Assert.AreEqual(EcologyDecisionKind.IdleOrPatrol, ignored.Kind);

            // Survivor steps inside TerritorialRadius (5.0f <= 6.5f) -> retaliates!
            var trespassSurvivor = new EcologyEntitySnapshot(1, EntityFaction.Survivor, new RoomId(0, 0), 5.0f, 0f, 0.15f);
            EcologyTargetDecision attack = FactionTargetResolver.Resolve(in nun, in nunProfile, new[] { trespassSurvivor });
            Assert.AreEqual(EcologyDecisionKind.ChaseAndAttack, attack.Kind);
            Assert.AreEqual(1, attack.TargetEntityId);

            // Loud noise inside TerritorialRadius * 1.35f (8.0f <= 8.775f) -> retaliates!
            var loudNearBorder = new EcologyEntitySnapshot(1, EntityFaction.Survivor, new RoomId(0, 0), 8.0f, 0f, 0.55f);
            EcologyTargetDecision soundAttack = FactionTargetResolver.Resolve(
                in nun,
                in nunProfile,
                new[] { loudNearBorder },
                hasLineOfSight: _ => false);
            Assert.AreEqual(EcologyDecisionKind.ChaseAndAttack, soundAttack.Kind);
            Assert.IsTrue(soundAttack.IsSoundTriggered);
        }

        [Test]
        public void Floor9To12TriggersThreeWayInfightingClash()
        {
            EntityEcologyProfile divineProfile = EntityEcologyProfile.For(EntityFaction.DivineDegraded, 10);
            EntityEcologyProfile oniProfile = EntityEcologyProfile.For(EntityFaction.FacilityOni, 10);

            var priest = new EcologyEntitySnapshot(12, EntityFaction.DivineDegraded, new RoomId(0, 0), 0f, 0f, 0.4f);
            var oni = new EcologyEntitySnapshot(2, EntityFaction.FacilityOni, new RoomId(0, 0), 8f, 0f, 0.6f);

            EcologyTargetDecision divineVsOni = FactionTargetResolver.Resolve(in priest, in divineProfile, new[] { oni });
            Assert.AreEqual(EcologyDecisionKind.InfightingClash, divineVsOni.Kind);
            Assert.AreEqual(2, divineVsOni.TargetEntityId);
            Assert.AreEqual(EntityFaction.FacilityOni, divineVsOni.TargetFaction);

            EcologyTargetDecision oniVsDivine = FactionTargetResolver.Resolve(in oni, in oniProfile, new[] { priest });
            Assert.AreEqual(EcologyDecisionKind.InfightingClash, oniVsDivine.Kind);
            Assert.AreEqual(12, oniVsDivine.TargetEntityId);
            Assert.AreEqual(EntityFaction.DivineDegraded, oniVsDivine.TargetFaction);
        }

        [Test]
        public void ResolverIgnoresSelfAndDeadEntities()
        {
            EntityEcologyProfile oniProfile = EntityEcologyProfile.For(EntityFaction.FacilityOni, 5);
            var oni = new EcologyEntitySnapshot(1, EntityFaction.FacilityOni, new RoomId(0, 0), 0f, 0f, 0.5f);
            var deadSurvivor = new EcologyEntitySnapshot(2, EntityFaction.Survivor, new RoomId(0, 0), 2f, 0f, 0.9f, isAlive: false);

            EcologyTargetDecision decision = FactionTargetResolver.Resolve(in oni, in oniProfile, new[] { oni, deadSurvivor });
            Assert.AreEqual(EcologyDecisionKind.IdleOrPatrol, decision.Kind);
            Assert.IsFalse(decision.HasTarget);
        }

        [Test]
        public void FloorEcologyPlannerEnforcesEntityCapAndRoomPlacementAcrossAllTwelveFloors()
        {
            RoomId spawnRoom = new RoomId(0, 0);
            RoomId chapelRoom = new RoomId(2, -1);
            RoomId quarantineRoom = new RoomId(-2, 1);
            var allRooms = new List<RoomId>
            {
                spawnRoom,
                chapelRoom,
                quarantineRoom,
                new RoomId(1, 0),
                new RoomId(0, 1),
                new RoomId(-1, 1),
                new RoomId(1, -1)
            };

            for (int floor = 1; floor <= 12; floor++)
            {
                for (int existingOni = 0; existingOni <= 7; existingOni++)
                {
                    var rng = new SeededRandom((ulong)(floor * 100 + existingOni + 7));
                    List<PlannedEcologySpawn> planned = FloorEcologyPlanner.PlanFloor(
                        floor,
                        existingOni,
                        allRooms,
                        spawnRoom,
                        chapelRoom,
                        quarantineRoom,
                        rng);

                    int total = existingOni + planned.Count;
                    if (existingOni <= EntityEcologyProfile.MaxActiveEntitiesPerFloor)
                    {
                        Assert.LessOrEqual(total, EntityEcologyProfile.MaxActiveEntitiesPerFloor,
                            $"Floor {floor} with {existingOni} existing Oni exceeded cap");
                    }
                    else
                    {
                        Assert.AreEqual(0, planned.Count, "Should spawn nothing when existingOni already exceeds cap");
                    }

                    bool hasChapelChurch = false;
                    foreach (PlannedEcologySpawn spawn in planned)
                    {
                        Assert.AreNotEqual(spawnRoom, spawn.SpawnRoom,
                            $"Floor {floor} must not spawn {spawn.CharacterId} inside spawnRoom");
                        Assert.AreEqual(floor, spawn.Profile.Floor);
                        Assert.AreEqual(spawn.Faction, spawn.Profile.Faction);

                        if (spawn.Faction == EntityFaction.DivineDegraded && spawn.SpawnRoom == chapelRoom)
                        {
                            hasChapelChurch = true;
                        }
                    }

                    if (existingOni < EntityEcologyProfile.MaxActiveEntitiesPerFloor)
                    {
                        Assert.IsTrue(hasChapelChurch, $"Floor {floor} should place primary Church entity in chapelRoom");
                    }
                }
            }
        }

        [Test]
        public void Floor9To12PlannerIncludesBothChurchCharactersForInfighting()
        {
            RoomId spawnRoom = new RoomId(0, 0);
            RoomId chapelRoom = new RoomId(2, 0);
            RoomId quarantineRoom = new RoomId(-2, 0);
            var allRooms = new List<RoomId>
            {
                spawnRoom,
                chapelRoom,
                quarantineRoom,
                new RoomId(1, 1),
                new RoomId(-1, -1)
            };

            List<PlannedEcologySpawn> planned = FloorEcologyPlanner.PlanFloor(
                floor: 10,
                existingOniCount: 3,
                allRooms,
                spawnRoom,
                chapelRoom,
                quarantineRoom,
                new SeededRandom(42));

            Assert.AreEqual(3, planned.Count);
            bool hasNun = false;
            bool hasPriest = false;
            int patientCount = 0;

            foreach (PlannedEcologySpawn s in planned)
            {
                if (s.CharacterId == EcologyCharacterId.TallNun_v1) hasNun = true;
                if (s.CharacterId == EcologyCharacterId.DarkPriest_v1) hasPriest = true;
                if (s.Faction == EntityFaction.DegradedPatient) patientCount++;
            }

            Assert.IsTrue(hasNun, "F9-12 should include TallNun_v1");
            Assert.IsTrue(hasPriest, "F9-12 should include DarkPriest_v1");
            Assert.AreEqual(1, patientCount, "F9-12 with 3 Oni should include 1 DegradedPatient");
        }
    }
}
