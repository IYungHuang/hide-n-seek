using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class ReconfigScheduleTests
    {
        [Test]
        public void FloorsOneAndTwoNeverReconfigure()
        {
            Assert.AreEqual(0, ReconfigRules.CountFor(1));
            Assert.AreEqual(0, ReconfigRules.CountFor(2));
            Assert.AreEqual(1, ReconfigRules.CountFor(3));
            Assert.AreEqual(1, ReconfigRules.CountFor(5));
            Assert.AreEqual(2, ReconfigRules.CountFor(6));
            ReconfigSchedule s = new ReconfigSchedule(1);
            s.Tick(10000f);
            Assert.AreEqual(ReconfigPhase.Idle, s.Phase);
        }

        [Test]
        public void TheFirstWarningStartsSoThatTheMoveBeginsAtOneMinute()
        {
            ReconfigSchedule s = new ReconfigSchedule(3);
            s.Tick(49.9f);
            Assert.AreEqual(ReconfigPhase.Idle, s.Phase);
            s.Tick(0.2f);
            Assert.AreEqual(ReconfigPhase.Warning, s.Phase);
            s.Tick(9.9f);
            Assert.AreEqual(ReconfigPhase.Spreading, s.Phase);
        }

        [Test]
        public void TheSecondComesTwoMinutesAfterTheFirstHasClosed()
        {
            ReconfigSchedule s = new ReconfigSchedule(6);
            s.Tick(60f + ReconfigRules.SpreadSeconds + ReconfigRules.SwapSeconds + ReconfigRules.CloseSeconds + 0.01f);
            Assert.AreEqual(ReconfigPhase.Idle, s.Phase);
            Assert.AreEqual(1, s.Done);
            s.Tick(109.9f);
            Assert.AreEqual(ReconfigPhase.Idle, s.Phase);
            s.Tick(0.2f);
            Assert.AreEqual(ReconfigPhase.Warning, s.Phase);
            s.Tick(10f + ReconfigRules.SpreadSeconds + ReconfigRules.SwapSeconds + ReconfigRules.CloseSeconds);
            Assert.AreEqual(2, s.Done);
            s.Tick(100000f);
            Assert.AreEqual(ReconfigPhase.Idle, s.Phase);
            Assert.AreEqual(2, s.Done);
        }

        [Test]
        public void FloorThreeStopsAfterOne()
        {
            ReconfigSchedule s = new ReconfigSchedule(3);
            s.Tick(100000f);
            Assert.AreEqual(1, s.Done);
            Assert.AreEqual(ReconfigPhase.Idle, s.Phase);
        }

        [Test]
        public void SpreadGoesFromZeroToOneAndBack()
        {
            ReconfigSchedule s = new ReconfigSchedule(3);
            s.Tick(50f);
            Assert.AreEqual(0f, s.Spread01);
            s.Tick(10f + 3f);
            Assert.AreEqual(ReconfigPhase.Spreading, s.Phase);
            Assert.IsTrue(s.IsMoving && s.IsApart);
            s.Tick(3.01f);
            Assert.AreEqual(ReconfigPhase.Swapping, s.Phase);
            Assert.AreEqual(1f, s.Spread01, 1e-4f);
            s.Tick(ReconfigRules.SwapSeconds + 6f);
            Assert.AreEqual(0f, s.Spread01);
            Assert.IsFalse(s.IsApart);
        }

        [Test]
        public void TravelStartsGentlyAndDocksHard()
        {
            const float T = 6f;
            Assert.AreEqual(0f, ReconfigRules.Travel01(0f, T));
            Assert.AreEqual(1f, ReconfigRules.Travel01(T, T), 1e-6f);
            float previous = 0f;
            float h = 0.02f;
            float peakAccel = 0f;
            float peakDecel = 0f;
            float lastSpeed = 0f;
            for (float t = h; t <= T + 1e-4f; t += h)
            {
                float x = ReconfigRules.Travel01(t, T);
                Assert.GreaterOrEqual(x, previous - 1e-6f);
                float speed = (x - previous) / h;
                float accel = (speed - lastSpeed) / h;
                if (t > h * 1.5f)
                {
                    peakAccel = System.Math.Max(peakAccel, accel);
                    peakDecel = System.Math.Max(peakDecel, -accel);
                }

                previous = x;
                lastSpeed = speed;
            }

            Assert.AreEqual(2f, peakDecel / peakAccel, 0.25f);
        }

        [Test]
        public void ASurvivorTopplesAtAboutOneAndAHalfMetresPerSecondSquared()
        {
            float a = BalanceRules.TopplingAccel(BodySpec.Player(), 9.81f);
            Assert.That(a, Is.InRange(1.3f, 1.8f));
        }

        [Test]
        public void TheSwapReplacesTheHold()
        {
            ReconfigSchedule s = new ReconfigSchedule(3);
            s.Tick(60f);
            Assert.AreEqual(ReconfigPhase.Spreading, s.Phase);
            s.Tick(ReconfigRules.SpreadSeconds);
            Assert.AreEqual(ReconfigPhase.Swapping, s.Phase);
            Assert.AreEqual(1f, s.Spread01, 1e-4f, "apart all through the swap");
            Assert.AreEqual(6f, ReconfigRules.SwapSeconds);
            s.Tick(ReconfigRules.SwapSeconds * 0.5f);
            Assert.AreEqual(ReconfigPhase.Swapping, s.Phase);
            s.Tick(ReconfigRules.SwapSeconds * 0.5f);
            Assert.AreEqual(ReconfigPhase.Closing, s.Phase);
            Assert.AreEqual(0, s.Done);
            s.Tick(ReconfigRules.CloseSeconds);
            Assert.AreEqual(ReconfigPhase.Idle, s.Phase);
            Assert.AreEqual(1, s.Done);
        }
    }
}
