using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class SlideRulesTests
    {
        private readonly SlideTuning tuning = new SlideTuning();

        [Test]
        public void CannotSlideBelowStartSpeed()
        {
            Assert.IsFalse(SlideRules.CanStart(4.9f, Gait.Sprint, tuning));
            Assert.IsTrue(SlideRules.CanStart(5f, Gait.Sprint, tuning));
        }

        [Test]
        public void CannotSlideWithoutSprint()
        {
            Assert.IsFalse(SlideRules.CanStart(6f, Gait.Run, tuning));
        }

        [Test]
        public void StartAddsKick()
        {
            Planar started = SlideRules.Start(new Planar(6f, 0f), tuning);
            Assert.AreEqual(7f, started.Length, 1e-4f);
            Assert.AreEqual(0f, started.Z, 1e-4f);
        }

        [Test]
        public void FrictionSlowsAlongDirection()
        {
            Planar slowed = SlideRules.Step(new Planar(7f, 0f), 0.5f, tuning);
            Assert.AreEqual(5f, slowed.X, 1e-4f);
            Assert.AreEqual(0f, slowed.Z, 1e-4f);
        }

        [Test]
        public void FrictionNeverReverses()
        {
            Planar slowed = SlideRules.Step(new Planar(1f, 0f), 1f, tuning);
            Assert.AreEqual(0f, slowed.Length, 1e-4f);
        }

        [Test]
        public void EndsBelowEndSpeedOrAfterMaxSeconds()
        {
            Assert.IsFalse(SlideRules.Ended(new Planar(5f, 0f), 0.5f, tuning));
            Assert.IsTrue(SlideRules.Ended(new Planar(1.3f, 0f), 0.5f, tuning));
            Assert.IsTrue(SlideRules.Ended(new Planar(5f, 0f), 1.2f, tuning));
        }
    }
}
