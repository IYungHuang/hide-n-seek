using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class DoorwayPriorityTests
    {
        [Test]
        public void TheOniFurtherIntoTheDoorwayGoesOnAndTheTwoAlwaysAgree()
        {
            Assert.IsTrue(DoorwayPriority.Yields(-1.2f, 0, -0.4f, 1), "the one further in has the way");
            Assert.IsFalse(DoorwayPriority.Yields(-0.4f, 1, -1.2f, 0));
            Assert.IsTrue(DoorwayPriority.Yields(-0.5f, 1, -0.48f, 0), "a near tie goes to the lower id");
            Assert.IsFalse(DoorwayPriority.Yields(-0.48f, 0, -0.5f, 1), "and the other one agrees");
            Assert.AreNotEqual(DoorwayPriority.Yields(-0.7f, 3, -0.7f, 5), DoorwayPriority.Yields(-0.7f, 5, -0.7f, 3), "exactly one of two gives way");
        }
    }
}
