using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class WatchRulesTests
    {
        private static float Along(Planar heading, float x, float z) => heading.X * x + heading.Z * z;

        [Test]
        public void OnTheCircleItWalksSquareToTheBody()
        {
            Planar heading = WatchRules.Heading(WatchRules.KeepDistance, 0f, 1);
            Assert.AreEqual(0f, Along(heading, 1f, 0f), 1e-4f);
            Assert.AreEqual(1f, heading.Z, 1e-4f);
            Assert.AreEqual(-1f, WatchRules.Heading(WatchRules.KeepDistance, 0f, -1).Z, 1e-4f, "the other way round");
        }

        [Test]
        public void FartherItBendsInNearerItBendsOutAndNeverStraightAtTheBody()
        {
            Assert.Greater(Along(WatchRules.Heading(4f, 0f, 1), 1f, 0f), 0f);
            Assert.Less(Along(WatchRules.Heading(1f, 0f, 1), 1f, 0f), 0f);
            float most = (float)System.Math.Sin(WatchRules.MaxBendDegrees * System.Math.PI / 180.0);
            Assert.AreEqual(most, Along(WatchRules.Heading(50f, 0f, 1), 1f, 0f), 1e-4f);
        }

        [Test]
        public void MuchTooNearItGoesStraightAway()
        {
            Assert.AreEqual(-1f, Along(WatchRules.Heading(0.5f, 0f, 1), 1f, 0f), 1e-3f);
        }

        [Test]
        public void TheWayIsAUnitVector()
        {
            Planar heading = WatchRules.Heading(1.3f, -2.2f, -1);
            Assert.AreEqual(1f, heading.X * heading.X + heading.Z * heading.Z, 1e-4f);
        }

        [Test]
        public void OnTopOfTheBodyItStillHasAWay()
        {
            Planar heading = WatchRules.Heading(0f, 0f, 1);
            Assert.AreEqual(1f, heading.X * heading.X + heading.Z * heading.Z, 1e-4f);
        }
    }
}
