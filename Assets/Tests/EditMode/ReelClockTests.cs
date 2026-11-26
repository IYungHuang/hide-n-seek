using NUnit.Framework;
using HideNSeek.Core;

namespace HideNSeek.Tests
{
    public class ReelClockTests
    {
        [Test]
        public void EachReelStartsWhereTheTapeDoes()
        {
            Assert.AreEqual("09:00:00:00", ReelClock.ReelTimecode(1, 0f));
            Assert.AreEqual("11:30:00:00", ReelClock.ReelTimecode(2, 0f));
            Assert.AreEqual("13:58:00:00", ReelClock.ReelTimecode(3, 0f));
        }

        [Test]
        public void TheCounterAddsPlayTimeAndFrames()
        {
            Assert.AreEqual("14:02:31:15", ReelClock.ReelTimecode(3, 271.5f));
        }

        [Test]
        public void TheWidthIsTheOldCounters()
        {
            Assert.AreEqual(CrtHudRules.Timecode(0f).Length, ReelClock.ReelTimecode(2, 123.4f).Length);
        }

        [Test]
        public void FromTheFourthFloorItCountsFromZeroAsBefore()
        {
            Assert.AreEqual(CrtHudRules.Timecode(65.5f), ReelClock.ReelTimecode(4, 65.5f));
            Assert.AreEqual(CrtHudRules.Timecode(65.5f), ReelClock.ReelTimecode(0, 65.5f));
        }

        [Test]
        public void BadSecondsCountAsZero()
        {
            Assert.AreEqual("09:00:00:00", ReelClock.ReelTimecode(1, float.NaN));
            Assert.AreEqual("09:00:00:00", ReelClock.ReelTimecode(1, -5f));
            Assert.AreEqual("09:00:00:00", ReelClock.ReelTimecode(1, float.PositiveInfinity));
            Assert.AreEqual("下午 1 時 58 分", ReelClock.ClippingTime(float.NaN));
            Assert.AreEqual("下午 1 時 58 分", ReelClock.ClippingTime(-3f));
        }

        [Test]
        public void TheNewspaperSaysItItsOwnWay()
        {
            Assert.AreEqual("下午 1 時 58 分", ReelClock.ClippingTime(0f));
            Assert.AreEqual("下午 2 時 31 分", ReelClock.ClippingTime(33 * 60f));
            Assert.AreEqual("下午 2 時 5 分", ReelClock.ClippingTime(7 * 60f));
        }

        [Test]
        public void PastNoonAndMidnightTheHourIsTwelve()
        {
            // 13:58 + 10 h 2 min = midnight; + 22 h 2 min = noon next day.
            Assert.AreEqual("上午 12 時 0 分", ReelClock.ClippingTime(10 * 3600 + 2 * 60));
            Assert.AreEqual("下午 12 時 0 分", ReelClock.ClippingTime(22 * 3600 + 2 * 60));
            Assert.AreEqual("上午 12 時 58 分", ReelClock.ClippingTime(11 * 3600));
        }

        [Test]
        public void TheClippingTimeFallsBackInOrder()
        {
            Assert.AreEqual(10f, ReelClock.ClippingSeconds(10f, 5f, 99f));
            Assert.AreEqual(5f, ReelClock.ClippingSeconds(float.NaN, 5f, 99f));
            Assert.AreEqual(99f, ReelClock.ClippingSeconds(float.NaN, float.NaN, 99f));
        }
    }
}
