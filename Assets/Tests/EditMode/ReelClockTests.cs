using System;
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
            Assert.AreEqual("16:10:00:00", ReelClock.ReelTimecode(4, 0f));
            Assert.AreEqual("18:45:00:00", ReelClock.ReelTimecode(5, 0f));
            Assert.AreEqual("20:15:00:00", ReelClock.ReelTimecode(6, 0f));
            Assert.AreEqual("21:05:00:00", ReelClock.ReelTimecode(7, 0f));
            Assert.AreEqual("21:40:00:00", ReelClock.ReelTimecode(8, 0f));
            Assert.AreEqual("22:12:00:00", ReelClock.ReelTimecode(9, 0f));
            Assert.AreEqual("22:48:00:00", ReelClock.ReelTimecode(10, 0f));
            Assert.AreEqual("23:14:00:00", ReelClock.ReelTimecode(11, 0f));
            Assert.AreEqual("23:42:00:00", ReelClock.ReelTimecode(12, 0f));
        }

        [Test]
        public void TheCounterAddsPlayTimeAndFrames()
        {
            Assert.AreEqual("14:02:31:15", ReelClock.ReelTimecode(3, 271.5f));
            Assert.AreEqual("22:18:05:00", ReelClock.ReelTimecode(9, 365f));
        }

        [Test]
        public void TheWidthIsTheOldCountersAcrossAllTwelveReels()
        {
            int expected = CrtHudRules.Timecode(0f).Length;
            for (int f = 1; f <= 12; f++)
            {
                Assert.AreEqual(expected, ReelClock.ReelTimecode(f, 123.4f).Length, "floor " + f);
            }
        }

        [Test]
        public void OutsideOneToTwelveItCountsFromZeroAsBefore()
        {
            Assert.AreEqual(CrtHudRules.Timecode(65.5f), ReelClock.ReelTimecode(0, 65.5f));
            Assert.AreEqual(CrtHudRules.Timecode(65.5f), ReelClock.ReelTimecode(13, 65.5f));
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

        [Test]
        public void BoxMappingAndDatesProgressFrom1965ToWatchingDay()
        {
            DateTime today = new DateTime(2026, 12, 6);
            Assert.AreEqual(0, ReelClock.BoxOfFloor(0));
            Assert.AreEqual(1, ReelClock.BoxOfFloor(1));
            Assert.AreEqual(1, ReelClock.BoxOfFloor(3));
            Assert.AreEqual(2, ReelClock.BoxOfFloor(4));
            Assert.AreEqual(2, ReelClock.BoxOfFloor(6));
            Assert.AreEqual(3, ReelClock.BoxOfFloor(7));
            Assert.AreEqual(3, ReelClock.BoxOfFloor(9));
            Assert.AreEqual(4, ReelClock.BoxOfFloor(10));
            Assert.AreEqual(4, ReelClock.BoxOfFloor(12));
            Assert.AreEqual(0, ReelClock.BoxOfFloor(13));

            Assert.AreEqual("1965-04-12", ReelClock.InnerReelDate(1, today));
            Assert.AreEqual("1965-04-12", ReelClock.InnerReelDate(3, today));
            Assert.AreEqual("1974-09-18", ReelClock.InnerReelDate(4, today));
            Assert.AreEqual("1989-11-03", ReelClock.InnerReelDate(5, today));
            Assert.AreEqual("2025-03-19", ReelClock.InnerReelDate(6, today));
            Assert.AreEqual("2026-12-02", ReelClock.InnerReelDate(10, today));
            Assert.AreEqual("2026-12-05", ReelClock.InnerReelDate(11, today));
            Assert.AreEqual("2026-12-06", ReelClock.InnerReelDate(12, today));

            Assert.AreEqual("", ReelClock.OuterDubDate(2, today));
            Assert.AreEqual("2025.6.14", ReelClock.OuterDubDate(5, today));
            Assert.AreEqual("2026.12.3", ReelClock.OuterDubDate(8, today));
            Assert.AreEqual("2026.12.9", ReelClock.OuterDubDate(10, today));
        }

        [Test]
        public void FormalAndModernTimeAndPeakSecondsFollowRules()
        {
            Assert.AreEqual("22 時 18 分", ReelClock.FormalTime(9, 360f));
            Assert.AreEqual("20:18", ReelClock.ModernTime(6, 180f));

            Assert.AreEqual(12f, ReelClock.PeakSeconds(12f, 20f, 5f, 99f));
            Assert.AreEqual(8f, ReelClock.PeakSeconds(20f, 8f, 5f, 99f));
            Assert.AreEqual(8f, ReelClock.PeakSeconds(float.NaN, 8f, 5f, 99f));
            Assert.AreEqual(5f, ReelClock.PeakSeconds(float.NaN, float.NaN, 5f, 99f));
            Assert.AreEqual(99f, ReelClock.PeakSeconds(float.NaN, float.NaN, float.NaN, 99f));
        }
    }
}
