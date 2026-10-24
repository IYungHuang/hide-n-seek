using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class DoorImpactTests
    {
        [Test]
        public void WalkingLosesTheBiggestShareSprintingTheSmallest()
        {
            float walk = DoorImpact.SpeedLoss(70f, 70f, 2.8f);
            float run = DoorImpact.SpeedLoss(70f, 70f, 4.6f);
            float sprint = DoorImpact.SpeedLoss(70f, 70f, 7.2f);
            Assert.AreEqual(1f, walk, 1e-4f);
            Assert.AreEqual(1f, run, 1e-4f);
            Assert.AreEqual(1f, sprint, 1e-4f);
            Assert.Greater(walk / 2.8f, run / 4.6f);
            Assert.Greater(run / 4.6f, sprint / 7.2f);
        }

        [Test]
        public void AHeavyOniBarelyNoticesADoor()
        {
            Assert.AreEqual(0.4667f, DoorImpact.SpeedLoss(70f, 150f, 4.59f), 1e-3f);
        }

        [Test]
        public void NeverLosesMoreThanItHas()
        {
            Assert.AreEqual(0.5f, DoorImpact.SpeedLoss(70f, 70f, 0.5f), 1e-4f);
            Assert.AreEqual(0f, DoorImpact.SpeedLoss(70f, 70f, 0f), 1e-4f);
        }

        [Test]
        public void LoudnessKeepsTodaysLevels()
        {
            Assert.AreEqual(0f, DoorImpact.Loudness(0f), 1e-4f);
            Assert.AreEqual(0.1f, DoorImpact.Loudness(70f * 2.8f), 1e-3f);
            Assert.AreEqual(0.35f, DoorImpact.Loudness(70f * 4.6f), 1e-3f);
            Assert.AreEqual(1f, DoorImpact.Loudness(70f * 6f), 1e-3f);
            Assert.AreEqual(1f, DoorImpact.Loudness(70f * 7.2f), 1e-3f);
            Assert.AreEqual(1f, DoorImpact.Loudness(150f * 4.59f), 1e-3f);

            float last = -1f;
            for (float p = 0f; p < 800f; p += 10f)
            {
                float loudness = DoorImpact.Loudness(p);
                Assert.GreaterOrEqual(loudness, last);
                last = loudness;
            }
        }
    }
}
