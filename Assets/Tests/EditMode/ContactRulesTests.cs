using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class ContactRulesTests
    {
        private static readonly ContactTuning Tuning = new ContactTuning();
        private static readonly Planar Forward = new Planar(0f, 1f);

        // The oni stands ahead of the target (+Z); a positive oni Z speed would move away, so "charging" is -Z.
        private static readonly Planar Still = new Planar(0f, 0f);

        private static Contact Touch(
            float distance, float targetTop = 1.7f, bool sliding = false, Planar? toOni = null,
            Planar? oniVelocity = null, Planar? targetVelocity = null)
        {
            return ContactRules.Classify(
                distance, 1.4f, 0.8f, 2.0f, 0f, targetTop, sliding, Forward, toOni ?? Forward,
                oniVelocity ?? Still, targetVelocity ?? Still, Tuning);
        }

        [Test]
        public void OutOfReachIsAMiss()
        {
            Assert.AreEqual(ContactGrade.Miss, Touch(1.6f).Grade);
        }

        [Test]
        public void UnderTheGrabIsAMiss()
        {
            Assert.AreEqual(ContactGrade.Miss, Touch(1.0f, 0.6f).Grade);
        }

        [Test]
        public void AStillPairIsJudgedByDistanceAlone()
        {
            Assert.AreEqual(ContactGrade.Graze, Touch(1.2f).Grade, "fingertips");
            Assert.AreEqual(ContactGrade.Grab, Touch(1.0f).Grade, "a hand on the body");
        }

        [Test]
        public void AChargingOniGrabsAStandingTargetAtTheEdgeOfReach()
        {
            // 1.38 m, the oni closing at 4.59 m/s: in 0.25 s the hand arrives with the target 0.23 m away.
            Assert.AreEqual(ContactGrade.Grab, Touch(1.38f, oniVelocity: new Planar(0f, -4.59f)).Grade);
        }

        [Test]
        public void FleeingAsFastOnlyGetsGrazed()
        {
            Contact contact = Touch(1.38f, oniVelocity: new Planar(0f, -4.59f), targetVelocity: new Planar(0f, -4.6f));
            Assert.AreEqual(ContactGrade.Graze, contact.Grade);
        }

        [Test]
        public void OutrunningTheHandIsAMiss()
        {
            // Sprinting away at 7.2 m/s from a 4.59 m/s oni: 1.38 + 2.61 x 0.25 = 2.03 m, beyond the reach.
            Contact contact = Touch(1.38f, oniVelocity: new Planar(0f, -4.59f), targetVelocity: new Planar(0f, -7.2f));
            Assert.AreEqual(ContactGrade.Miss, contact.Grade);
        }

        [Test]
        public void RunningIntoTheOniIsAGrab()
        {
            Assert.AreEqual(ContactGrade.Grab, Touch(1.3f, targetVelocity: new Planar(0f, 4.6f)).Grade);
        }

        [Test]
        public void CuttingAcrossFastTearsFree()
        {
            Assert.AreEqual(ContactGrade.Graze, Touch(0.9f, targetVelocity: new Planar(4.6f, 0f)).Grade, "4.6 m/s sideways");
            Assert.AreEqual(ContactGrade.Grab, Touch(0.9f, targetVelocity: new Planar(2.0f, 0f)).Grade, "2 m/s sideways");
        }

        [Test]
        public void ASlidingTargetIsOnlyGrazed()
        {
            Assert.AreEqual(ContactGrade.Graze, Touch(1.0f, 1.0f, true).Grade);
        }

        [Test]
        public void BadVelocitiesAreTreatedAsStill()
        {
            Contact contact = Touch(1.0f, oniVelocity: new Planar(float.NaN, float.PositiveInfinity));
            Assert.AreEqual(ContactGrade.Grab, contact.Grade);
        }

        [Test]
        public void SideComesFromWhereTheOniIs()
        {
            Assert.AreEqual(ContactSide.Front, Touch(1f, toOni: new Planar(0f, 1f)).Side);
            Assert.AreEqual(ContactSide.Side, Touch(1f, toOni: new Planar(1f, 0f)).Side);
            Assert.AreEqual(ContactSide.Back, Touch(1f, toOni: new Planar(0f, -1f)).Side);
            Assert.AreEqual(ContactSide.Front, Touch(1f, toOni: new Planar(0f, 0f)).Side);
        }
    }
}
