using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class BodySpecTests
    {
        [Test]
        public void ThePlayerStartsAsTodaysNumbers()
        {
            BodySpec body = BodySpec.Player();
            Assert.AreEqual(0.35f, body.Radius);
            Assert.AreEqual(1.8f, body.Height);
            Assert.AreEqual(1.65f, body.CameraHeight);
            Assert.AreEqual(1.5f, body.SightTargetHeight);
            Assert.AreEqual(1.0f, body.ChestHeight);
        }

        [Test]
        public void MassAndForcesStartAsDesigned()
        {
            BodySpec player = BodySpec.Player();
            BodySpec oni = BodySpec.Oni();
            Assert.AreEqual(70f, player.Mass);
            Assert.AreEqual(420f, player.DriveForce);
            Assert.AreEqual(630f, player.BrakeForce);
            Assert.AreEqual(150f, oni.Mass);
            Assert.AreEqual(525f, oni.DriveForce);
            Assert.AreEqual(750f, oni.BrakeForce);
            Assert.Greater(player.DriveForce / player.Mass, oni.DriveForce / oni.Mass, "the big oni gets going slower");
        }

        [Test]
        public void TheOniStartsAsTodaysNumbers()
        {
            BodySpec body = BodySpec.Oni();
            Assert.AreEqual(0.45f, body.Radius);
            Assert.AreEqual(2.2f, body.Height);
            Assert.AreEqual(0.8f, body.EyeHeight);
            Assert.AreEqual(0f, body.EyeForward);
            Assert.AreEqual(1.4f, body.CatchReach);
        }

        [Test]
        public void EachCallGivesItsOwnCopy()
        {
            BodySpec a = BodySpec.Oni();
            a.Radius = 2f;
            Assert.AreEqual(0.45f, BodySpec.Oni().Radius);
        }
    }
}
