using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    public class VentsAndLaddersTests
    {
        [Test]
        public void LadderAndVentNoiseRulesMatchPlanESpecs()
        {
            float noiseThreshold = new OniTuning().NoiseThreshold;

            // Ladder: quiet slow climb <= 0.20, normal noisy, slide down loud >= 0.90
            Assert.LessOrEqual(LadderRules.NoiseFor(true, quietHeld: true, slideDownHeld: false), noiseThreshold);
            Assert.Greater(LadderRules.NoiseFor(true, quietHeld: false, slideDownHeld: false), noiseThreshold);
            Assert.GreaterOrEqual(LadderRules.NoiseFor(true, quietHeld: false, slideDownHeld: true), 0.90f);

            Assert.IsTrue(LadderRules.CanHeavyOniPullOff(1.8f));
            Assert.IsFalse(LadderRules.CanHeavyOniPullOff(2.5f));

            // Vent crawl: quiet <= 0.20, normal noisy
            Assert.LessOrEqual(VentCrawlRules.NoiseFor(true, quietHeld: true), noiseThreshold);
            Assert.Greater(VentCrawlRules.NoiseFor(true, quietHeld: false), noiseThreshold);
        }

        [Test]
        public void StalkerFitsVentDuctWhileHeavyOnisCannot()
        {
            BodySpec stalker = OniArchetypeCatalog.For(OniArchetype.Stalker).Body();
            BodySpec standard = OniArchetypeCatalog.For(OniArchetype.Standard).Body();
            BodySpec breaker = OniArchetypeCatalog.For(OniArchetype.Breaker).Body();

            Assert.IsTrue(VentCrawlRules.CanOniFit(stalker), "Stalker (crouch 0.85m) must fit inside 1.00m vent.");
            Assert.IsFalse(VentCrawlRules.CanOniFit(standard), "Standard Oni must not fit inside 1.00m vent.");
            Assert.IsFalse(VentCrawlRules.CanOniFit(breaker), "Breaker Oni must not fit inside 1.00m vent.");
        }

        [Test]
        public void VentPurgeEvaluatesWarningAndPurgingWithSpikes()
        {
            Assert.AreEqual(VentPurgeState.Safe, VentCrawlRules.EvaluatePurge(10f, 20f, false));
            Assert.AreEqual(VentPurgeState.Warning, VentCrawlRules.EvaluatePurge(17f, 20f, false));
            Assert.AreEqual(VentPurgeState.Purging, VentCrawlRules.EvaluatePurge(20f, 20f, true));
        }

        [Test]
        public void VentNetworkGraphReconnectsAfterRoomRotationAndClosesAtAbyss()
        {
            var r0 = new RoomId(0, 0);
            var r1 = new RoomId(0, 1); // EdgeOffsets[0] = (0, 1) -> worldEdge 0 from r0, worldEdge 3 from r1
            var arrangement = new FloorArrangement(new[] { r0, r1 });

            var sockets = new Dictionary<RoomId, VentSocketKind[]>
            {
                { r0, new[] { VentSocketKind.HighEdgeVent, VentSocketKind.None, VentSocketKind.None, VentSocketKind.None, VentSocketKind.None, VentSocketKind.None } },
                { r1, new[] { VentSocketKind.None, VentSocketKind.None, VentSocketKind.None, VentSocketKind.HighEdgeVent, VentSocketKind.None, VentSocketKind.None } }
            };

            // Initially aligned: r0 local 0 (world 0) meets r1 local 3 (world 3)
            VentNetworkGraph graph1 = VentNetworkGraph.Rebuild(arrangement, sockets);
            Assert.IsTrue(graph1.IsOpen(r0, 0));
            Assert.IsTrue(graph1.IsOpen(r1, 3));
            Assert.AreEqual(1, graph1.Connections.Count);

            // Rotate r0 by +1 step (60 deg): local 0 now faces worldEdge 1 (abyss/empty), so damper closes
            arrangement.Place(r0, arrangement.CellOf(r0), 1);
            VentNetworkGraph graph2 = VentNetworkGraph.Rebuild(arrangement, sockets);
            Assert.IsFalse(graph2.IsOpen(r0, 0), "Damper must close when rotated to face empty abyss.");
            Assert.IsFalse(graph2.IsOpen(r1, 3), "Opposing damper must close when neighbor socket rotates away.");
            Assert.AreEqual(0, graph2.Connections.Count);
        }

        [Test]
        public void LadderLookClampAndHardLandingThresholdsMatchSpec()
        {
            Assert.AreEqual(LadderRules.MaxLookYawDegrees, LadderRules.ClampLookYaw(200f), 1e-4f);
            Assert.AreEqual(-LadderRules.MaxLookYawDegrees, LadderRules.ClampLookYaw(-200f), 1e-4f);
            Assert.AreEqual(45f, LadderRules.ClampLookYaw(45f), 1e-4f);

            Assert.AreEqual(LadderRules.MinLookPitchDegrees, LadderRules.ClampLookPitch(-85f), 1e-4f);
            Assert.AreEqual(LadderRules.MaxLookPitchDegrees, LadderRules.ClampLookPitch(89f), 1e-4f);
            Assert.AreEqual(10f, LadderRules.ClampLookPitch(10f), 1e-4f);

            Assert.IsFalse(LadderRules.IsHardLanding(2.5f));
            Assert.IsTrue(LadderRules.IsHardLanding(2.7f));
        }

        [Test]
        public void VentCrawlSpeedAndNoiseTiersMatchSpec()
        {
            Assert.Less(VentCrawlRules.SpeedFor(quietHeld: true, fastHeld: false), VentCrawlRules.SpeedFor(quietHeld: false, fastHeld: false));
            Assert.Greater(VentCrawlRules.SpeedFor(quietHeld: false, fastHeld: true), VentCrawlRules.SpeedFor(quietHeld: false, fastHeld: false));

            Assert.Less(VentCrawlRules.NoiseFor(true, quietHeld: true, fastHeld: false), VentCrawlRules.NoiseFor(true, quietHeld: false, fastHeld: false));
            Assert.Greater(VentCrawlRules.NoiseFor(true, quietHeld: false, fastHeld: true), VentCrawlRules.NoiseFor(true, quietHeld: false, fastHeld: false));
            Assert.Less(VentCrawlRules.QuietGrateOpenNoise, VentCrawlRules.KickGrateOpenNoise);
        }
    }
}
