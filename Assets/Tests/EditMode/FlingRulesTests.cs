using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class FlingRulesTests
    {
        [Test]
        public void TheArmsWorkBecomesTheThrownBodysSpeed()
        {
            // sqrt(2 F d / m): 400 N through 0.5 m on 50 kg is 2.83 m/s.
            Assert.AreEqual(2.828f, FlingRules.ArmPushSpeed(400f, 0.5f, 50f), 1e-3f);
            Assert.AreEqual(0f, FlingRules.ArmPushSpeed(0f, 0.5f, 50f));
        }

        [Test]
        public void AStalkerThrowsASurvivorAtAboutTwoAndAHalfMetresASecond()
        {
            BodySpec stalker = BodySpec.Stalker(), survivor = BodySpec.Player();
            float expected = (float)System.Math.Sqrt(2.0 * PushRules.GripLimit(stalker.Strength) * stalker.ArmReach / survivor.Mass);
            float speed = FlingRules.ThrowSpeed(stalker, survivor);
            Assert.AreEqual(expected, speed, 1e-4f);
            Assert.That(speed, Is.InRange(2.2f, 2.9f));
        }

        [Test]
        public void ALyingBodySlidesToAStopOnTheFloorsFriction()
        {
            BodySpec survivor = BodySpec.Player();
            // v^2 / (2 mu g): 4 m/s at mu 0.5 slides 1.63 m.
            Assert.AreEqual(16f / (2f * 0.5f * 9.81f), FlingRules.SlideDistance(survivor, 4f, 9.81f), 1e-3f);
            Assert.AreEqual(0.5f * survivor.Mass * 9.81f, FlingRules.LyingFrictionForce(survivor, 4f, 9.81f, 0.02f), 1e-3f);
            Assert.AreEqual(survivor.Mass * 0.01f / 0.02f, FlingRules.LyingFrictionForce(survivor, 0.01f, 9.81f, 0.02f), 1e-3f, "never more than stops it this step");
        }
    }
}
