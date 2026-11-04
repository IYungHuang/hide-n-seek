using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class StartFloorArgumentTests
    {
        [Test]
        public void ReadsTheFloorAfterTheOption()
        {
            Assert.IsTrue(StartFloorArgument.TryRead(new[] { "game", "-startFloor", "3" }, out int floor));
            Assert.AreEqual(3, floor);
        }

        [TestCase(new object[] { new string[0] })]
        [TestCase(new object[] { new[] { "game" } })]
        [TestCase(new object[] { new[] { "game", "-startFloor" } })]
        [TestCase(new object[] { new[] { "game", "-startFloor", "x" } })]
        [TestCase(new object[] { new[] { "game", "-startFloor", "0" } })]
        public void AnythingElseLeavesTheFirstFloor(string[] args)
        {
            Assert.IsFalse(StartFloorArgument.TryRead(args, out _));
        }
    }
}
