using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class VisionConeTests
    {
        // Facing +Z, half angle 60, range 32.
        private static bool Sees(float x, float z, float range = 32f)
        {
            return VisionCone.Contains(0f, 0f, 0f, 1f, x, z, 60f, range);
        }

        [Test]
        public void TargetStraightAheadIsSeen()
        {
            Assert.IsTrue(Sees(0f, 10f));
        }

        [Test]
        public void TargetBeyondRangeIsNotSeen()
        {
            Assert.IsFalse(Sees(0f, 40f));
        }

        [Test]
        public void TargetBehindIsNotSeen()
        {
            Assert.IsFalse(Sees(0f, -5f));
        }

        [Test]
        public void TargetWithinHalfAngleIsSeenAndOutsideIsNot()
        {
            Assert.IsTrue(Sees(10f, 10f), "45 degrees off");
            Assert.IsFalse(Sees(10f, 3f), "about 73 degrees off");
        }

        [Test]
        public void ExactHalfAngleBoundaryCounts()
        {
            // 60 degrees off the +Z axis: x = sin60 * d, z = cos60 * d.
            Assert.IsTrue(Sees(8.660254f, 5f));
        }

        [Test]
        public void TargetOnTheOriginIsSeen()
        {
            Assert.IsTrue(Sees(0f, 0f));
        }

        [Test]
        public void ZeroFacingSeesNothing()
        {
            Assert.IsFalse(VisionCone.Contains(0f, 0f, 0f, 0f, 0f, 5f, 60f, 32f));
        }

        [Test]
        public void FacingIsNormalizedSoItsLengthDoesNotMatter()
        {
            Assert.IsTrue(VisionCone.Contains(0f, 0f, 0f, 7f, 0f, 10f, 60f, 32f));
            Assert.IsFalse(VisionCone.Contains(0f, 0f, 0f, 0.01f, 0f, -10f, 60f, 32f));
        }
    }
}
