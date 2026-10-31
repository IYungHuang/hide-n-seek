using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class GrabPushRulesTests
    {
        [Test]
        public void TheHandsReachFartherAsTheEscapeProgresses()
        {
            Assert.AreEqual(0.05f, GrabPushRules.Reach(0f, 1f), 0.0001f);
            Assert.AreEqual(0.20f, GrabPushRules.Reach(1f, 1f), 0.0001f);
            Assert.Greater(GrabPushRules.Reach(0.8f, 1f), GrabPushRules.Reach(0.2f, 1f));
        }

        [Test]
        public void ProgressBeyondTheRangeIsClamped()
        {
            Assert.AreEqual(GrabPushRules.Reach(1f, 1f), GrabPushRules.Reach(3f, 1f), 0.0001f);
            Assert.AreEqual(GrabPushRules.Reach(0f, 1f), GrabPushRules.Reach(-2f, 1f), 0.0001f);
        }

        [Test]
        public void ALosingStruggleDragsTheHandsBack()
        {
            Assert.Less(GrabPushRules.Reach(0.5f, 0f), 0.05f, "pulled in toward the oni");
            Assert.Less(GrabPushRules.Reach(0.5f, -2f), GrabPushRules.Reach(0.5f, 1f));
            Assert.Less(GrabPushRules.Reach(0f, 0f), 0f, "behind where a push starts");
        }
    }
}
