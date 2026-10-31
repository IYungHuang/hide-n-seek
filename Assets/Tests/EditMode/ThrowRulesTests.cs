using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class ThrowRulesTests
    {
        private readonly ThrowTuning tuning = new ThrowTuning();

        [Test]
        public void ATapUsesTheOldThrow()
        {
            Assert.IsTrue(ThrowRules.IsTap(0.1f, tuning));
            float speed = ThrowRules.Speed(0.1f, tuning);
            Assert.AreEqual(13f, speed, 0.0001f);
            Assert.AreEqual(3.2f, ThrowRules.Lift(speed, tuning), 0.0001f);
        }

        [Test]
        public void HoldingBuildsSpeed()
        {
            Assert.IsFalse(ThrowRules.IsTap(0.7f, tuning));
            float speed = ThrowRules.Speed(0.7f, tuning);
            Assert.AreEqual(11.5f, speed, 0.0001f);
            Assert.AreEqual(3.2f * 11.5f / 13f, ThrowRules.Lift(speed, tuning), 0.0001f);
        }

        [Test]
        public void ChargeCapsAtFullSpeed()
        {
            Assert.AreEqual(16f, ThrowRules.Speed(1.2f, tuning), 0.0001f);
            Assert.AreEqual(16f, ThrowRules.Speed(9f, tuning), 0.0001f);
        }

        [Test]
        public void BadTimesAreTaps()
        {
            Assert.IsTrue(ThrowRules.IsTap(float.NaN, tuning));
            Assert.IsTrue(ThrowRules.IsTap(-1f, tuning));
            Assert.AreEqual(13f, ThrowRules.Speed(float.NaN, tuning), 0.0001f);
            Assert.AreEqual(13f, ThrowRules.Speed(-1f, tuning), 0.0001f);
        }
    }
}
