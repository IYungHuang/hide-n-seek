using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class RoomPathingTests
    {
        private readonly HoneycombLayout layout = new HoneycombLayout(4, 4);

        [Test]
        public void NextStepIsAdjacentAndShortens()
        {
            RoomId from = new RoomId(0, 0);
            RoomId to = new RoomId(3, 3);
            Assert.IsTrue(RoomPathing.TryNextStep(layout, from, to, out RoomId step));
            Assert.IsTrue(new List<RoomId>(layout.Neighbors(from)).Contains(step));

            int steps = 0;
            RoomId at = from;
            while (at != to && steps < 20)
            {
                Assert.IsTrue(RoomPathing.TryNextStep(layout, at, to, out at));
                steps++;
            }

            Assert.AreEqual(to, at);
            Assert.AreEqual(6, steps);
        }

        [Test]
        public void NoStepToSelfOrOutsideRoom()
        {
            Assert.IsFalse(RoomPathing.TryNextStep(layout, new RoomId(1, 1), new RoomId(1, 1), out _));
            Assert.IsFalse(RoomPathing.TryNextStep(layout, new RoomId(1, 1), new RoomId(9, 9), out _));
        }

        [Test]
        public void CollectWithinRespectsDistanceBand()
        {
            List<RoomId> rooms = new List<RoomId>();
            RoomPathing.CollectWithin(layout, new RoomId(0, 0), 0, 0, rooms);
            CollectionAssert.AreEqual(new[] { new RoomId(0, 0) }, rooms);

            rooms.Clear();
            RoomPathing.CollectWithin(layout, new RoomId(0, 0), 1, 1, rooms);
            Assert.AreEqual(2, rooms.Count);
        }

        [Test]
        public void ContinueKeepsHeading()
        {
            Assert.IsTrue(layout.TryContinue(new RoomId(0, 1), new RoomId(1, 1), out RoomId next));
            Assert.AreEqual(new RoomId(2, 1), next);
            Assert.IsFalse(layout.TryContinue(new RoomId(2, 1), new RoomId(3, 1), out _));
            Assert.IsFalse(layout.TryContinue(new RoomId(0, 0), new RoomId(3, 3), out _));
        }
    }
}
