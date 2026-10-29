using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class GrabStyleTests
    {
        private static readonly GrabStyleTuning Tuning = new GrabStyleTuning();

        [Test]
        public void HeavyBodiesPin() =>
            Assert.AreEqual(GrabStyle.Pin, GrabStyleRules.For(BodySpec.ForArchetype(OniArchetype.Breaker), Tuning));

        [Test]
        public void LightBodiesDrag() =>
            Assert.AreEqual(GrabStyle.Drag, GrabStyleRules.For(BodySpec.ForArchetype(OniArchetype.Stalker), Tuning));

        [Test]
        public void TheStandardOniIsMixed() =>
            Assert.AreEqual(GrabStyle.Mixed, GrabStyleRules.For(BodySpec.ForArchetype(OniArchetype.Standard), Tuning));

        [Test]
        public void ThresholdsAreInclusive()
        {
            Assert.AreEqual(GrabStyle.Pin, GrabStyleRules.For(new BodySpec { Mass = 200f }, Tuning));
            Assert.AreEqual(GrabStyle.Drag, GrabStyleRules.For(new BodySpec { Mass = 90f }, Tuning));
            Assert.AreEqual(GrabStyle.Mixed, GrabStyleRules.For(new BodySpec { Mass = 150f }, Tuning));
        }
    }
}
