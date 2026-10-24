using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class EffortTests
    {
        [Test]
        public void RunningOnEmptyIsStillAtLeastWalking()
        {
            Assert.AreEqual(2.8f, Effort.TopSpeed(2.8f, 4.6f, 0f), 1e-4f);
            Assert.AreEqual(2.8f, Effort.TopSpeed(2.8f, 7.2f, 0f), 1e-4f);
            Assert.AreEqual(4.6f, Effort.TopSpeed(2.8f, 4.6f, 1f), 1e-4f);
        }

        [Test]
        public void WalkingIgnoresEffort()
        {
            Assert.AreEqual(2.8f, Effort.TopSpeed(2.8f, 2.8f, 0f), 1e-4f);
        }

        [Test]
        public void ATiredOniChasesAtItsWalk()
        {
            Assert.AreEqual(2.52f, Effort.TopSpeed(2.52f, 4.59f, 0f), 1e-4f);
        }

        [Test]
        public void AnEmptyPlayerIsNotSlowerThanATiredOni()
        {
            Assert.Greater(Effort.TopSpeed(2.8f, 4.6f, 0f), Effort.TopSpeed(2.52f, 4.59f, 0f));
        }

        [Test]
        public void TiredLegsPushHalfAsHard()
        {
            Assert.AreEqual(210f, Effort.DriveForce(420f, 0f), 1e-3f);
            Assert.AreEqual(420f, Effort.DriveForce(420f, 1f), 1e-3f);
        }
    }
}
