using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class SpikeDeadZoneTests
    {
        // A wall at x = 6 whose room lies toward -x: the zone runs from (6, 0) into the room, 2 m deep, 3 m across.
        private static SpikeDeadZone Zone() => new SpikeDeadZone(6f, 0f, -1f, 0f, CrackRules.DeadZoneDepth, CrackRules.DeadZoneWidth);

        [Test]
        public void InsideIsDead()
        {
            Assert.IsTrue(Zone().Contains(5f, 0f));
            Assert.IsTrue(Zone().Contains(4.2f, 1.4f));
            Assert.IsTrue(Zone().Contains(4.2f, -1.4f));
        }

        [Test]
        public void BehindTheWallIsNot()
        {
            Assert.IsFalse(Zone().Contains(6.5f, 0f));
        }

        [Test]
        public void PastTheDepthIsNot()
        {
            Assert.IsFalse(Zone().Contains(3.9f, 0f));
        }

        [Test]
        public void BesideItIsNot()
        {
            Assert.IsFalse(Zone().Contains(5f, 1.6f));
            Assert.IsFalse(Zone().Contains(5f, -1.6f));
        }

        [Test]
        public void ItWorksAlongAnyDirection()
        {
            SpikeDeadZone diagonal = new SpikeDeadZone(0f, 0f, 1f, 1f, 2f, 3f);
            Assert.IsTrue(diagonal.Contains(1f, 1f));
            Assert.IsTrue(diagonal.Contains(1.5f, 0.5f), "0.7 m off the axis is inside the width");
            Assert.IsFalse(diagonal.Contains(2.2f, 0f), "1.56 m off the axis is outside half the width");
        }
    }
}
