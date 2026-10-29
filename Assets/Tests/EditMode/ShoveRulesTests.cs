using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class ShoveRulesTests
    {
        private static readonly ShoveTuning Tuning = new ShoveTuning();

        [Test]
        public void ASprintingShoverAlmostFreesFromALightOni() =>
            Assert.AreEqual(0.9f, ShoveRules.Progress(70f, 6f, 65f, Tuning), 1e-4f);

        [Test]
        public void ABreakerTakesMoreThanOneShove() =>
            Assert.Less(ShoveRules.Progress(70f, 6f, 220f, Tuning), 0.5f);

        [Test]
        public void ShovesNeedAMovingBody()
        {
            Assert.AreEqual(0f, ShoveRules.Progress(70f, 1.0f, 150f, Tuning));
            Assert.AreEqual(0f, ShoveRules.Progress(0f, 6f, 150f, Tuning));
            Assert.AreEqual(0f, ShoveRules.Progress(70f, 6f, 0f, Tuning));
            Assert.AreEqual(0f, ShoveRules.Progress(float.NaN, 6f, 150f, Tuning));
            Assert.AreEqual(0f, ShoveRules.Progress(70f, float.NaN, 150f, Tuning));
            Assert.AreEqual(0f, ShoveRules.Progress(70f, 6f, float.NaN, Tuning));
        }
    }
}
