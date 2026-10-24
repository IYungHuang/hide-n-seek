using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class CatchRulesTests
    {
        [Test]
        public void StandingOniCatchesCrouchedPlayer()
        {
            Assert.IsTrue(CatchRules.InReach(1f, 1.4f, 0.8f, 2.0f, 0f, 1.1f));
        }

        [Test]
        public void StandingOniMissesSlidingPlayer()
        {
            Assert.IsFalse(CatchRules.InReach(1f, 1.4f, 0.8f, 2.0f, 0f, 0.6f));
        }

        [Test]
        public void CrouchedOniCatchesSlidingPlayer()
        {
            BodySpec oni = BodySpec.Oni();
            float scale = oni.Scale(oni.CrouchHeight);
            Assert.IsTrue(CatchRules.InReach(1f, 1.4f, oni.GrabLow * scale, oni.GrabHigh * scale, 0f, 0.6f));
        }

        [Test]
        public void OutOfReachIsNeverCaught()
        {
            Assert.IsFalse(CatchRules.InReach(1.5f, 1.4f, 0f, 3f, 0f, 1.8f));
        }
    }
}
