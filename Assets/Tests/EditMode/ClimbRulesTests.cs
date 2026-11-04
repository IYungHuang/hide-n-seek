using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class ClimbRulesTests
    {
        private const float Jump = 0.9f;

        [Test]
        public void TheCrateIsClimbedButNotAHigherBlockNorOneTheJumpClears()
        {
            Assert.IsTrue(ClimbRules.CanClimb(1.2f, 0.4f, Jump));
            Assert.IsFalse(ClimbRules.CanClimb(1.3f, 0.4f, Jump), "too high");
            Assert.IsFalse(ClimbRules.CanClimb(0.8f, 0.4f, Jump), "the jump gets there by itself");
        }

        [Test]
        public void TheFeetMustBeNearTheEdgeAndUnderIt()
        {
            Assert.IsFalse(ClimbRules.CanClimb(1.2f, 1.0f, Jump), "out of reach");
            Assert.IsFalse(ClimbRules.CanClimb(1.2f, -0.1f, Jump), "already above it");
        }

        [Test]
        public void PlayEntersTheClipLaterTheCloserTheFeetAreToTheEdge()
        {
            Assert.AreEqual(16f / 30f, ClimbRules.EntrySeconds(0.59f), 1e-3f);
            Assert.AreEqual(23f / 30f, ClimbRules.EntrySeconds(0f), 1e-3f);
            Assert.Less(ClimbRules.EntrySeconds(0.6f), ClimbRules.EntrySeconds(0.3f));
        }

        [Test]
        public void TheFeetAreOverTheEdgeBeforeTheBodyGoesForward()
        {
            float entry = ClimbRules.EntrySeconds(0.5f);
            Assert.AreEqual(0f, ClimbRules.Rise(entry, entry), 1e-4f);
            Assert.AreEqual(1f, ClimbRules.Rise(ClimbRules.RiseEndSeconds, entry), 1e-4f);
            Assert.AreEqual(0f, ClimbRules.Forward(ClimbRules.ForwardFromSeconds), 1e-4f);
            Assert.AreEqual(1f, ClimbRules.Forward(ClimbRules.ClipSeconds), 1e-4f);
            Assert.Greater(ClimbRules.Rise(ClimbRules.ForwardFromSeconds, entry), 0.8f);
        }
    }
}
