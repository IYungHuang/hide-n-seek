using System;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    public class FloorDescentPlannerTests
    {
        [Test]
        public void ClampsOutOfRangeFloorsToMinAndMax()
        {
            FloorDescentProfile floorZero = FloorDescentProfile.ForFloor(0);
            FloorDescentProfile floorNeg = FloorDescentPlanner.ForFloor(-5);
            FloorDescentProfile floorOne = FloorDescentProfile.ForFloor(1);
            FloorDescentProfile floorThirteen = FloorDescentProfile.ForFloor(13);
            FloorDescentProfile floorNinetyNine = FloorDescentPlanner.ForFloor(99);
            FloorDescentProfile floorTwelve = FloorDescentProfile.ForFloor(12);

            Assert.AreEqual(FloorDescentProfile.MinFloor, floorZero.Floor);
            Assert.AreEqual(floorOne.Tier, floorZero.Tier);
            Assert.AreEqual(floorOne.VisualChapterIndex, floorZero.VisualChapterIndex);
            Assert.AreEqual(floorOne.ChapelStage, floorZero.ChapelStage);
            Assert.AreEqual(0f, floorZero.AmbientDreadFactor, 1e-5f);

            Assert.AreEqual(FloorDescentProfile.MinFloor, floorNeg.Floor);
            Assert.AreEqual(floorOne.Tier, floorNeg.Tier);

            Assert.AreEqual(FloorDescentProfile.MaxFloor, floorThirteen.Floor);
            Assert.AreEqual(FloorDescentProfile.MaxFloor, floorNinetyNine.Floor);
            Assert.AreEqual(floorTwelve.Tier, floorNinetyNine.Tier);
            Assert.AreEqual(floorTwelve.VisualChapterIndex, floorNinetyNine.VisualChapterIndex);
            Assert.AreEqual(floorTwelve.ChapelStage, floorNinetyNine.ChapelStage);
            Assert.AreEqual(1f, floorNinetyNine.AmbientDreadFactor, 1e-5f);
        }

        [Test]
        public void AllTwelveFloorsMapToExactTiersChaptersStagesAndMetrics()
        {
            float prevDread = -1f;

            for (int floor = 1; floor <= 12; floor++)
            {
                FloorDescentProfile profile = FloorDescentProfile.ForFloor(floor);
                FloorDescentProfile helperProfile = FloorDescentPlanner.ForFloor(floor);

                Assert.AreEqual(floor, profile.Floor);
                Assert.AreEqual(profile.Floor, helperProfile.Floor);
                Assert.AreEqual(profile.Tier, helperProfile.Tier);
                Assert.AreEqual(profile.ChapelStage, helperProfile.ChapelStage);

                Assert.Greater(profile.AmbientDreadFactor, prevDread, $"Floor {floor} dread must strictly increase.");
                prevDread = profile.AmbientDreadFactor;

                if (floor <= 3)
                {
                    Assert.AreEqual(DescentTier.ColdWarIndustrial, profile.Tier);
                    Assert.AreEqual(0, profile.VisualChapterIndex);
                    Assert.AreEqual(ChapelMutationStage.Stage1_Intact, profile.ChapelStage);
                    Assert.AreEqual(0.22f, profile.LampFaultChance, 1e-5f);
                    Assert.AreEqual(42f, profile.DistantHorrorCueIntervalSeconds, 1e-5f);
                    Assert.AreEqual(0.35f, profile.SteamBurstIntensity, 1e-5f);
                    Assert.IsFalse(profile.ChapelHasColdMist);
                    Assert.IsFalse(profile.ChapelHasCollapsedRubble);
                }
                else if (floor <= 5)
                {
                    Assert.AreEqual(DescentTier.ArchiveTransition, profile.Tier);
                    Assert.AreEqual(1, profile.VisualChapterIndex);
                    Assert.AreEqual(ChapelMutationStage.Stage2_DampTilted, profile.ChapelStage);
                    Assert.AreEqual(0.38f, profile.LampFaultChance, 1e-5f);
                    Assert.AreEqual(30f, profile.DistantHorrorCueIntervalSeconds, 1e-5f);
                    Assert.AreEqual(0.55f, profile.SteamBurstIntensity, 1e-5f);
                    Assert.IsFalse(profile.ChapelHasColdMist);
                    Assert.IsFalse(profile.ChapelHasCollapsedRubble);
                }
                else if (floor <= 8)
                {
                    Assert.AreEqual(DescentTier.DeepContainment, profile.Tier);
                    Assert.AreEqual(2, profile.VisualChapterIndex);
                    Assert.AreEqual(ChapelMutationStage.Stage2_5_MistyAnomalous, profile.ChapelStage);
                    Assert.AreEqual(0.52f, profile.LampFaultChance, 1e-5f);
                    Assert.AreEqual(22f, profile.DistantHorrorCueIntervalSeconds, 1e-5f);
                    Assert.AreEqual(0.75f, profile.SteamBurstIntensity, 1e-5f);
                    Assert.IsTrue(profile.ChapelHasColdMist);
                    Assert.IsFalse(profile.ChapelHasCollapsedRubble);
                }
                else
                {
                    Assert.AreEqual(DescentTier.InfernalAbyss, profile.Tier);
                    Assert.AreEqual(3, profile.VisualChapterIndex);
                    Assert.AreEqual(ChapelMutationStage.Stage3_CollapsedAbyss, profile.ChapelStage);
                    Assert.AreEqual(0.72f, profile.LampFaultChance, 1e-5f);
                    Assert.AreEqual(15f, profile.DistantHorrorCueIntervalSeconds, 1e-5f);
                    Assert.AreEqual(1.0f, profile.SteamBurstIntensity, 1e-5f);
                    Assert.IsTrue(profile.ChapelHasColdMist);
                    Assert.IsTrue(profile.ChapelHasCollapsedRubble);
                }
            }

            Assert.AreEqual(0f, FloorDescentProfile.ForFloor(1).AmbientDreadFactor, 1e-5f);
            Assert.AreEqual(1f, FloorDescentProfile.ForFloor(12).AmbientDreadFactor, 1e-5f);
        }

        [Test]
        public void ArchetypeWeightsShiftAcrossDescentTiers()
        {
            FloorDescentProfile t1 = FloorDescentProfile.ForFloor(1);  // ColdWarIndustrial
            FloorDescentProfile t2 = FloorDescentProfile.ForFloor(4);  // ArchiveTransition
            FloorDescentProfile t3 = FloorDescentProfile.ForFloor(7);  // DeepContainment
            FloorDescentProfile t4 = FloorDescentProfile.ForFloor(11); // InfernalAbyss

            foreach (RoomArchetypeId id in Enum.GetValues(typeof(RoomArchetypeId)))
            {
                Assert.Greater(t1.ArchetypeWeight(id), 0f, $"Tier 1 weight for {id} must be positive.");
                Assert.Greater(t2.ArchetypeWeight(id), 0f, $"Tier 2 weight for {id} must be positive.");
                Assert.Greater(t3.ArchetypeWeight(id), 0f, $"Tier 3 weight for {id} must be positive.");
                Assert.Greater(t4.ArchetypeWeight(id), 0f, $"Tier 4 weight for {id} must be positive.");
            }

            // F1-3 favors industrial/life-support rooms over deep containment.
            Assert.Greater(t1.ArchetypeWeight(RoomArchetypeId.Utility), t3.ArchetypeWeight(RoomArchetypeId.Utility));
            Assert.Greater(t1.ArchetypeWeight(RoomArchetypeId.SubterraneanLavatory), t3.ArchetypeWeight(RoomArchetypeId.SubterraneanLavatory));
            Assert.Greater(t1.ArchetypeWeight(RoomArchetypeId.VentilationAtrium), t3.ArchetypeWeight(RoomArchetypeId.VentilationAtrium));

            // F4-5 elevates Observatory and CagedInspection over F1-3.
            Assert.Greater(t2.ArchetypeWeight(RoomArchetypeId.Observatory), t1.ArchetypeWeight(RoomArchetypeId.Observatory));
            Assert.Greater(t2.ArchetypeWeight(RoomArchetypeId.CagedInspection), t1.ArchetypeWeight(RoomArchetypeId.CagedInspection));

            // F6-8 elevates QuarantineWard and BlackoutSubstation over F1-3.
            Assert.Greater(t3.ArchetypeWeight(RoomArchetypeId.QuarantineWard), t1.ArchetypeWeight(RoomArchetypeId.QuarantineWard));
            Assert.Greater(t3.ArchetypeWeight(RoomArchetypeId.BlackoutSubstation), t1.ArchetypeWeight(RoomArchetypeId.BlackoutSubstation));

            // F9-12 elevates FloodedPump, DrillingTunnel, BlackoutSubstation, and QuarantineWard.
            Assert.Greater(t4.ArchetypeWeight(RoomArchetypeId.FloodedPump), t3.ArchetypeWeight(RoomArchetypeId.FloodedPump));
            Assert.Greater(t4.ArchetypeWeight(RoomArchetypeId.DrillingTunnel), t3.ArchetypeWeight(RoomArchetypeId.DrillingTunnel));
            Assert.Greater(t4.ArchetypeWeight(RoomArchetypeId.BlackoutSubstation), t3.ArchetypeWeight(RoomArchetypeId.BlackoutSubstation));
            Assert.Greater(t4.ArchetypeWeight(RoomArchetypeId.QuarantineWard), t1.ArchetypeWeight(RoomArchetypeId.QuarantineWard));
        }

        [Test]
        public void FloorArchetypePlannerPreservesSubterraneanChapelOnEveryFloor1To12()
        {
            for (int floor = 1; floor <= 12; floor++)
            {
                int gridSize = floor >= 10 ? 6 : (floor >= 6 ? 5 : 4);
                FloorDescentProfile profile = FloorDescentProfile.ForFloor(floor);

                for (ulong seed = 1; seed <= 8; seed++)
                {
                    MazeTopology topology = new ProceduralHoneycombGenerator().Generate(
                        MazeGenParams.Default(gridSize, gridSize, seed * 41UL + (ulong)floor));

                    Dictionary<RoomId, RoomArchetypeAssignment> plan = FloorArchetypePlanner.Plan(
                        topology, floor, topology.SpawnCoord, topology.ExitCoord, new SeededRandom(seed * 113UL), null, profile);

                    bool hasChapel = false;
                    foreach (RoomArchetypeAssignment assignment in plan.Values)
                    {
                        if (assignment.Archetype == RoomArchetypeId.SubterraneanChapel)
                        {
                            hasChapel = true;
                        }

                        if (floor == 1)
                        {
                            Assert.AreNotEqual(RoomArchetypeId.FloodedPump, assignment.Archetype);
                            Assert.AreNotEqual(RoomArchetypeId.BlackoutSubstation, assignment.Archetype);
                        }
                        else if (floor == 2)
                        {
                            Assert.AreNotEqual(RoomArchetypeId.BlackoutSubstation, assignment.Archetype);
                        }
                    }

                    Assert.IsTrue(hasChapel, $"Floor {floor} seed {seed} must guarantee SubterraneanChapel anchor.");
                }
            }
        }
    }
}
