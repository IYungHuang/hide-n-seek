using HideNSeek.Core;
using HideNSeek.EditorTools;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class SurvivorDownClipTests
    {
        [Test]
        public void TheFallAndRiseTimesInCoreAreTheOnesMeasuredFromTheClips()
        {
            Assert.AreEqual(SurvivorDownMeasure.FallGroundSeconds(), FlingRules.FallGroundSeconds, 0.02f, "copy from Hide-N-Seek > Measure Survivor Down Clips");
            Assert.AreEqual(SurvivorDownMeasure.RiseStandSeconds(), FlingRules.RiseStandSeconds, 0.02f);
        }

        [Test]
        public void AThrownBodyIsDownAboutOneAndAHalfSecondsAndRisesInAboutThree()
        {
            Assert.AreEqual(1.48f, FlingRules.DownSeconds, 0.02f);
            Assert.AreEqual(3.33f, FlingRules.RiseSeconds, 0.02f);
        }
    }
}
