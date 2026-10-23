using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class HoneycombLayoutTests
    {
        private readonly HoneycombLayout layout = new HoneycombLayout(4, 4);

        [Test]
        public void HasWidthTimesHeightRooms()
        {
            Assert.AreEqual(16, layout.Rooms.Count);
        }

        [Test]
        public void CornerRoomHasTwoNeighbors()
        {
            Assert.AreEqual(2, layout.Neighbors(new RoomId(0, 0)).Count);
        }

        [Test]
        public void InteriorRoomHasSixNeighbors()
        {
            Assert.AreEqual(6, layout.Neighbors(new RoomId(1, 1)).Count);
        }

        [Test]
        public void NeighborsAreSymmetric()
        {
            foreach (RoomId room in layout.Rooms)
            {
                foreach (RoomId neighbor in layout.Neighbors(room))
                {
                    Assert.IsTrue(layout.Neighbors(neighbor).Contains(room), room + " <-> " + neighbor);
                }
            }
        }

        [Test]
        public void ConnectionCountMatchesParallelogramHexGrid()
        {
            int directed = layout.Rooms.Sum(room => layout.Neighbors(room).Count);
            Assert.AreEqual(33, directed / 2);
        }

        [Test]
        public void EdgeIndexFollowsGeometryOrder()
        {
            Assert.IsTrue(layout.TryGetNeighbor(new RoomId(1, 1), 0, out RoomId up));
            Assert.AreEqual(new RoomId(1, 2), up);
            Assert.IsTrue(layout.TryGetNeighbor(new RoomId(1, 1), 5, out RoomId right));
            Assert.AreEqual(new RoomId(2, 1), right);
            Assert.IsFalse(layout.TryGetNeighbor(new RoomId(0, 0), 2, out _));
        }

        [Test]
        public void UnknownRoomHasNoNeighbors()
        {
            Assert.IsEmpty(layout.Neighbors(new RoomId(9, 9)));
        }
    }
}
