using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class SpikeCycleTests
    {
        private static bool RunFor(SpikeCycle cycle, float seconds, out bool rose)
        {
            rose = false;
            for (float t = 0f; t < seconds; t += 0.1f)
            {
                rose |= cycle.Tick(0.1f);
            }

            return cycle.Raised;
        }

        [Test]
        public void SpikesStayDownDuringSafeTime()
        {
            SpikeCycle cycle = new SpikeCycle(5f, 2f);
            Assert.IsFalse(RunFor(cycle, 4.5f, out bool rose));
            Assert.IsFalse(rose);
        }

        [Test]
        public void SpikesRiseAfterSafeTime()
        {
            SpikeCycle cycle = new SpikeCycle(5f, 2f);
            Assert.IsTrue(RunFor(cycle, 5.2f, out bool rose));
            Assert.IsTrue(rose);
        }

        [Test]
        public void SpikesRetractTwoSecondsAfterRisingThenRearm()
        {
            SpikeCycle cycle = new SpikeCycle(5f, 2f);
            RunFor(cycle, 5.2f, out _);
            Assert.IsTrue(RunFor(cycle, 1.5f, out _), "still raised before 2 s");
            Assert.IsFalse(RunFor(cycle, 1f, out _), "retracted after 2 s");
            Assert.Less(cycle.StayTime, 1f, "countdown starts over");
        }

        [Test]
        public void StayingLongEnoughRaisesSpikesAgain()
        {
            SpikeCycle cycle = new SpikeCycle(5f, 2f);
            int rises = 0;
            for (float t = 0f; t < 16f; t += 0.1f)
            {
                if (cycle.Tick(0.1f))
                {
                    rises++;
                }
            }

            Assert.AreEqual(2, rises);
        }

        [Test]
        public void ResetClearsRaisedAndTime()
        {
            SpikeCycle cycle = new SpikeCycle(5f, 2f);
            RunFor(cycle, 5.5f, out _);
            cycle.Reset();
            Assert.IsFalse(cycle.Raised);
            Assert.AreEqual(0f, cycle.StayTime);
        }

        [Test]
        public void StayTimeReadsFullWhileRaised()
        {
            SpikeCycle cycle = new SpikeCycle(5f, 2f);
            RunFor(cycle, 5.5f, out _);
            Assert.AreEqual(5f, cycle.StayTime);
        }

        [Test]
        public void NewDurationsKeepTheClocksPlace()
        {
            SpikeCycle cycle = new SpikeCycle(16f, 2f);
            RunFor(cycle, 5f, out _);
            float at = cycle.StayTime;
            cycle.SetDurations(20f, 2f);
            Assert.AreEqual(at, cycle.StayTime, 1e-4f);

            cycle.SetDurations(3f, 2f);
            Assert.IsTrue(cycle.Tick(0.1f), "a shorter wait already passed rises on the next tick");
        }

        [Test]
        public void TimingAddsEverySourceAndTakesEachBack()
        {
            SpikeTiming timing = new SpikeTiming(16f, 2f);
            object card = new object();
            object item = new object();
            timing.Adjust(card, 1.5f);
            timing.Adjust(item, -4f, 1f);
            Assert.AreEqual(13.5f, timing.SafeSeconds, 1e-4f);
            Assert.AreEqual(3f, timing.RaisedSeconds, 1e-4f);

            timing.Adjust(card, 3f);
            Assert.AreEqual(15f, timing.SafeSeconds, 1e-4f, "a source's second change replaces its first");

            timing.Clear(item);
            Assert.AreEqual(19f, timing.SafeSeconds, 1e-4f);
            Assert.AreEqual(2f, timing.RaisedSeconds, 1e-4f);

            timing.Adjust(item, -100f, -100f);
            Assert.AreEqual(0f, timing.SafeSeconds);
            Assert.AreEqual(0f, timing.RaisedSeconds);

            timing.ClearAll();
            Assert.AreEqual(16f, timing.SafeSeconds);
        }
    }
}
