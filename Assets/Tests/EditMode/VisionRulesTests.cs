using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class VisionRulesTests
    {
        [Test]
        public void FullWidthUpToAWalkNarrowerByAFifthAtARun()
        {
            Assert.AreEqual(60f, VisionRules.HalfAngle(60f, 0f, 2.5f, 4.5f), 1e-4f);
            Assert.AreEqual(60f, VisionRules.HalfAngle(60f, 2.5f, 2.5f, 4.5f), 1e-4f);
            Assert.AreEqual(54f, VisionRules.HalfAngle(60f, 3.5f, 2.5f, 4.5f), 1e-4f);
            Assert.AreEqual(48f, VisionRules.HalfAngle(60f, 4.5f, 2.5f, 4.5f), 1e-4f);
            Assert.AreEqual(48f, VisionRules.HalfAngle(60f, 9f, 2.5f, 4.5f), 1e-4f, "no narrower past a run");
        }

        [Test]
        public void AKindWithNoRunAboveItsWalkKeepsItsWidth()
        {
            Assert.AreEqual(60f, VisionRules.HalfAngle(60f, 5f, 3f, 3f), 1e-4f);
        }
    }
}
