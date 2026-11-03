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
            // With the survivor's 0.25 m capsule (2026-11-03) the Stalker's reach decides too (with 0.35 its capsule did: 0.67).
            Assert.AreEqual(BodySpec.Stalker().ArmReach * 0.85f + 0.16f, stalker, 1e-4f);
        }

        [Test]
        public void TheArmourBoxSetsAHoldFloorAheadAndAtItsCorner()
        {
            BodySpec player = BodySpec.Player();
            BodySpec oni = BodySpec.Oni();
            // Straight ahead the plate (front 0.54) + the player's radius is under the reach term, which decides.
            Assert.AreEqual(0.97f * 0.85f + 0.16f, GrabGeometry.HoldDistance(oni, player), 1e-4f);
            Assert.AreEqual(oni.ArmourFront + player.Radius, GrabGeometry.ArmourClearance(oni, player.Radius, 0f, 1f), 1e-4f);
            // To the side: half width + radius.
            Assert.AreEqual(oni.ArmourHalfWidth + player.Radius, GrabGeometry.ArmourClearance(oni, player.Radius, 1f, 0f), 1e-4f);
            // Behind: back + radius.
            Assert.AreEqual(oni.ArmourBack + player.Radius, GrabGeometry.ArmourClearance(oni, player.Radius, 0f, -1f), 1e-4f);
            // Through the front corner a circle clears the box when it is a radius past the corner.
            float corner = (float)System.Math.Sqrt(oni.ArmourHalfWidth * oni.ArmourHalfWidth + oni.ArmourFront * oni.ArmourFront);
            Assert.AreEqual(corner + player.Radius, GrabGeometry.ArmourClearance(oni, player.Radius, oni.ArmourHalfWidth, oni.ArmourFront), 1e-4f);
            // A target as wide as the survivor's old capsule clears the corner further out than the reach; the 0.25 m survivor does not.
            BodySpec fat = BodySpec.Player();
            fat.Radius = 0.35f;
            Assert.Greater(GrabGeometry.HoldDistance(oni, fat, oni.ArmourHalfWidth, oni.ArmourFront), GrabGeometry.HoldDistance(oni, fat), "held at the corner is further out than held ahead");
            Assert.AreEqual(GrabGeometry.HoldDistance(oni, player), GrabGeometry.HoldDistance(oni, player, oni.ArmourHalfWidth, oni.ArmourFront), 1e-4f);
            // A body without armour is not changed by any direction.
            BodySpec stalker = BodySpec.Stalker();
            Assert.AreEqual(GrabGeometry.HoldDistance(stalker, player), GrabGeometry.HoldDistance(stalker, player, 1f, 1f), 1e-6f);
        }

        [Test]
        public void TheShoulderBlockHoldsAStandingTargetOffOnlyWhereItReachesTheBlock()
        {
            // A box 0.8 wide on each side, 0.2 deep each way, from 1.6 to 1.8 m, on an oni with a thin chest.
            var oni = new BodySpec { ArmReach = 0.1f, Radius = 0.1f, ShoulderHalfWidth = 0.8f, ShoulderFront = 0.2f, ShoulderBack = 0.2f, ShoulderBottom = 1.6f, ShoulderTop = 1.8f };
            Assert.IsTrue(oni.HasShoulders);
            var tall = new BodySpec { Radius = 0.3f, Height = 1.8f, TorsoHalfDepth = 0.1f };
            var short_ = new BodySpec { Radius = 0.3f, Height = 1.5f, TorsoHalfDepth = 0.1f };
            // The capsule is 0.3 wide up to 1.5 m, then rounds off: at the block's underside (1.6 m) it is sqrt(0.3^2 - 0.1^2) wide.
            float radiusAtBlock = (float)System.Math.Sqrt(0.3f * 0.3f - 0.1f * 0.1f);
            Assert.AreEqual(0.8f + radiusAtBlock, GrabGeometry.HoldDistance(oni, tall, 1f, 0f), 1e-4f, "held to the side: the box's half width plus the capsule's width at the block");
            Assert.AreEqual(GrabGeometry.ShoulderClearance(oni, tall, 1f, 0f), GrabGeometry.HoldDistance(oni, tall, 1f, 0f), 1e-5f);
            Assert.AreEqual(0.2f + radiusAtBlock, GrabGeometry.HoldDistance(oni, tall), 1e-4f, "straight ahead: the block's front plus the capsule's width at the block (more than the capsules' 0.1 + 0.3)");
            Assert.AreEqual(0f, GrabGeometry.ShoulderClearance(oni, short_, 1f, 0f), "a target that stands under the block's underside is not held off by it");
            Assert.AreEqual(0.4f, GrabGeometry.HoldDistance(oni, short_, 1f, 0f), 1e-4f, "so only the capsules decide");
        }

        [Test]
        public void TheMeasuredShoulderBlocksDoNotChangeAnyHoldThatTheChestBlockAndReachAlreadySet()
        {
            foreach (BodySpec oni in new[] { BodySpec.Oni(), BodySpec.Breaker() })
            {
                BodySpec player = BodySpec.Player();
                for (int angle = 0; angle <= 180; angle += 15)
                {
                    float sideways = (float)System.Math.Sin(angle * System.Math.PI / 180.0);
                    float ahead = (float)System.Math.Cos(angle * System.Math.PI / 180.0);
                    float with = GrabGeometry.HoldDistance(oni, player, sideways, ahead);
                    float chestOnly = System.Math.Max(System.Math.Max(oni.ArmReach * GrabGeometry.ReachBend + player.TorsoHalfDepth, oni.Radius + player.Radius), GrabGeometry.ArmourClearance(oni, player.Radius, sideways, ahead));
                    float chestAndLegs = System.Math.Max(chestOnly, GrabGeometry.LegClearance(oni, player, sideways, ahead));
                    Assert.AreEqual(chestAndLegs, with, 1e-4f, oni.ShoulderHalfWidth + " m half width at " + angle + " degrees: the chest block, the reach or the lower body already holds the target further than the pauldrons would");
                }
            }
        }

        [Test]
        public void TheLowerBodyBlockHoldsAFullHeightTargetOffAtTheFrontCorners()
        {
            // A box 0.8 wide each side, 0.3 deep each way, from 0.35 to 1.1 m, on an oni with a thin chest and short reach.
            var oni = new BodySpec { ArmReach = 0.1f, Radius = 0.1f, LegHalfWidth = 0.8f, LegFront = 0.3f, LegBack = 0.3f, LegBottom = 0.35f, LegTop = 1.1f };
            Assert.IsTrue(oni.HasLegs);
            var target = new BodySpec { Radius = 0.3f, Height = 1.8f, TorsoHalfDepth = 0.1f };
            Assert.AreEqual(1.1f, GrabGeometry.HoldDistance(oni, target, 1f, 0f), 1e-4f, "to the side: half width plus the full radius (the capsule is 0.3 wide at knee height)");
            Assert.AreEqual(0.6f, GrabGeometry.HoldDistance(oni, target), 1e-4f, "straight ahead: front plus radius");
            Assert.AreEqual(0f, GrabGeometry.LegClearance(oni, new BodySpec { Radius = 0.3f, Height = 0.3f }, 1f, 0f), "a target under the block's underside is not held off by it");
        }

        [Test]
        public void TheMeasuredLowerBodyBlocksChangeTheHoldOnlyAtTheFrontCorners()
        {
            // The lower body's holds at the front corners, for a target of the survivor's old 0.35 m capsule (the geometry; the
            // survivor itself is 0.25 m since 2026-11-03, and for it the reach decides at every angle: below).
            BodySpec player = BodySpec.Player();
            BodySpec fat = BodySpec.Player();
            fat.Radius = 0.35f;
            foreach ((BodySpec oni, int angle, float expected) in new[]
            {
                (BodySpec.Oni(), 45, 1.043f), (BodySpec.Oni(), 60, 1.048f), (BodySpec.Breaker(), 45, 1.160f), (BodySpec.Breaker(), 60, 1.176f)
            })
            {
                float sideways = (float)System.Math.Sin(angle * System.Math.PI / 180.0);
                float ahead = (float)System.Math.Cos(angle * System.Math.PI / 180.0);
                Assert.AreEqual(expected, GrabGeometry.HoldDistance(oni, fat, sideways, ahead), 1e-3f, oni.Radius + " m oni at " + angle + " degrees");
                Assert.AreEqual(oni.ArmReach * GrabGeometry.ReachBend + player.TorsoHalfDepth, GrabGeometry.HoldDistance(oni, player, sideways, ahead), 1e-4f,
                    "a 0.25 m survivor is held at the oni's reach");
            }

            // Straight ahead, to the side and straight behind the holds stay as they were (the existing hold tests cover those).
            foreach (BodySpec oni in new[] { BodySpec.Oni(), BodySpec.Breaker() })
            {
                foreach (int angle in new[] { 0, 90, 180 })
                {
                    float sideways = (float)System.Math.Sin(angle * System.Math.PI / 180.0);
                    float ahead = (float)System.Math.Cos(angle * System.Math.PI / 180.0);
                    Assert.Less(GrabGeometry.LegClearance(oni, player, sideways, ahead), GrabGeometry.HoldDistance(oni, player, sideways, ahead) + 1e-4f);
                    float chestAndReach = System.Math.Max(System.Math.Max(oni.ArmReach * GrabGeometry.ReachBend + player.TorsoHalfDepth, oni.Radius + player.Radius), GrabGeometry.ArmourClearance(oni, player.Radius, sideways, ahead));
                    Assert.AreEqual(chestAndReach, GrabGeometry.HoldDistance(oni, player, sideways, ahead), 1e-4f, angle + " degrees is unchanged");
                }
            }
        }
    }
}
