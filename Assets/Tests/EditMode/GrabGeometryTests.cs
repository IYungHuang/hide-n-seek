using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class GrabGeometryTests
    {
        [Test]
        public void HoldDistanceAddsReachAndTheTargetsBody()
        {
            var oni = new BodySpec { ArmReach = 0.7f, Radius = 0.1f, TorsoHalfDepth = 5f };
            var target = new BodySpec { TorsoHalfDepth = 0.15f, Radius = 0.1f };
            Assert.AreEqual(0.7f * 0.85f + 0.15f, GrabGeometry.HoldDistance(oni, target), 1e-5f);
        }

        [Test]
        public void ThePlayerBodyIsNeverEnteredByTheOnisBody()
        {
            var oni = new BodySpec { ArmReach = 0.2f, Radius = 0.45f };
            var target = new BodySpec { TorsoHalfDepth = 0.1f, Radius = 0.35f };
            Assert.AreEqual(0.80f, GrabGeometry.HoldDistance(oni, target), 1e-5f);
        }

        [Test]
        public void ABiggerOniHoldsFromFurther()
        {
            BodySpec player = BodySpec.Player();
            float standard = GrabGeometry.HoldDistance(BodySpec.Oni(), player);
            float breaker = GrabGeometry.HoldDistance(BodySpec.Breaker(), player);
            float stalker = GrabGeometry.HoldDistance(BodySpec.Stalker(), player);
            Assert.Greater(breaker, standard);
            Assert.Greater(standard, stalker);
            Assert.AreEqual(0.97f * 0.85f + 0.16f, standard, 1e-4f);
            Assert.AreEqual(1.15f * 0.85f + 0.16f, breaker, 1e-4f);
            Assert.AreEqual(0.32f + 0.35f, stalker, 1e-4f, "the Stalker's reach is shorter than its capsules, so the capsules decide");
        }
    }
}
