using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class CrtHudRulesTests
    {
        private static readonly CrtScreenTuning Tuning = new CrtScreenTuning();

        [Test]
        public void Timecode_ShowsHoursMinutesSecondsFrames()
        {
            Assert.AreEqual("00:00:00:00", CrtHudRules.Timecode(0f));
            Assert.AreEqual("00:03:41:15", CrtHudRules.Timecode(221.5f));
            Assert.AreEqual("01:01:01:00", CrtHudRules.Timecode(3661f));
        }

        [Test]
        public void Timecode_FramesNeverReachTheFrameRate()
        {
            Assert.AreEqual("00:00:00:29", CrtHudRules.Timecode(0.9999f));
        }

        [Test]
        public void Timecode_BadInputReadsZero()
        {
            Assert.AreEqual("00:00:00:00", CrtHudRules.Timecode(-5f));
            Assert.AreEqual("00:00:00:00", CrtHudRules.Timecode(float.NaN));
            Assert.AreEqual("00:00:00:00", CrtHudRules.Timecode(float.PositiveInfinity));
        }

        [Test]
        public void RecDot_BlinksOncePerSecond()
        {
            Assert.IsTrue(CrtHudRules.RecLit(3.0f));
            Assert.IsTrue(CrtHudRules.RecLit(3.49f));
            Assert.IsFalse(CrtHudRules.RecLit(3.5f));
            Assert.IsFalse(CrtHudRules.RecLit(3.99f));
        }

        [Test]
        public void PostLines_AppearOneEveryTwoTenths()
        {
            Assert.AreEqual(1, CrtHudRules.PostLines(0f, false, Tuning));
            Assert.AreEqual(1, CrtHudRules.PostLines(0.19f, false, Tuning));
            Assert.AreEqual(2, CrtHudRules.PostLines(0.2f, false, Tuning));
            Assert.AreEqual(3, CrtHudRules.PostLines(0.4f, false, Tuning));
            Assert.AreEqual(3, CrtHudRules.PostLines(0.85f, false, Tuning));
        }

        [Test]
        public void PostLines_GoneAfterTheTestAndWhenSimplified()
        {
            Assert.AreEqual(0, CrtHudRules.PostLines(0.9f, false, Tuning));
            Assert.AreEqual(0, CrtHudRules.PostLines(-1f, false, Tuning));
            Assert.AreEqual(0, CrtHudRules.PostLines(0.3f, true, Tuning));
        }

        [Test]
        public void PostAlpha_HoldsThenFadesToZero()
        {
            Assert.AreEqual(1f, CrtHudRules.PostAlpha(0.5f, false, Tuning), 1e-4f);
            Assert.AreEqual(1f, CrtHudRules.PostAlpha(0.8f, false, Tuning), 1e-4f);
            Assert.AreEqual(0.5f, CrtHudRules.PostAlpha(0.85f, false, Tuning), 1e-3f);
            Assert.AreEqual(0f, CrtHudRules.PostAlpha(0.9f, false, Tuning), 1e-4f);
            Assert.AreEqual(0f, CrtHudRules.PostAlpha(0.5f, true, Tuning), 1e-4f);
        }
    }
}
