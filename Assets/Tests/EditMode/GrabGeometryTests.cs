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

        [Test]
        public void TheArmourBoxSetsAHoldFloorAheadAndAtItsCorner()
        {
            BodySpec player = BodySpec.Player();
            BodySpec oni = BodySpec.Oni();
            // Straight ahead the plate (front 0.54) + the player's radius 0.35 is under the reach term, which decides.
            Assert.AreEqual(0.97f * 0.85f + 0.16f, GrabGeometry.HoldDistance(oni, player), 1e-4f);
            Assert.AreEqual(oni.ArmourFront + player.Radius, GrabGeometry.ArmourClearance(oni, player.Radius, 0f, 1f), 1e-4f);
            // To the side: half width + radius.
            Assert.AreEqual(oni.ArmourHalfWidth + player.Radius, GrabGeometry.ArmourClearance(oni, player.Radius, 1f, 0f), 1e-4f);
            // Behind: back + radius.
            Assert.AreEqual(oni.ArmourBack + player.Radius, GrabGeometry.ArmourClearance(oni, player.Radius, 0f, -1f), 1e-4f);
            // Through the front corner a circle clears the box when it is a radius past the corner.
            float corner = (float)System.Math.Sqrt(oni.ArmourHalfWidth * oni.ArmourHalfWidth + oni.ArmourFront * oni.ArmourFront);
            Assert.AreEqual(corner + player.Radius, GrabGeometry.ArmourClearance(oni, player.Radius, oni.ArmourHalfWidth, oni.ArmourFront), 1e-4f);
            Assert.Greater(GrabGeometry.HoldDistance(oni, player, oni.ArmourHalfWidth, oni.ArmourFront), GrabGeometry.HoldDistance(oni, player), "held at the corner is further out than held ahead");
            // A body without armour is not changed by any direction.
            BodySpec stalker = BodySpec.Stalker();
            Assert.AreEqual(GrabGeometry.HoldDistance(stalker, player), GrabGeometry.HoldDistance(stalker, player, 1f, 1f), 1e-6f);
        }
    }
}
