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
