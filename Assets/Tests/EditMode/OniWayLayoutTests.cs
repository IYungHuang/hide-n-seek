using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class OniWayLayoutTests
    {
        // a (0,0), b (1,0), c (0,1): a edge 5 faces b, a edge 0 faces c, b edge 1 faces c.
        private static readonly RoomId A = new RoomId(0, 0);
        private static readonly RoomId B = new RoomId(1, 0);
        private static readonly RoomId C = new RoomId(0, 1);

        [Test]
        public void ACrackIsANeighbourForTheOniButNotForTheFloor()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B, C });
            doors[A, 5] = EdgeDoorKind.Swing;
            ArrangedLayout floor = new ArrangedLayout(new FloorArrangement(doors.Rooms), doors);
            OniWayLayout oni = new OniWayLayout(floor);
            CollectionAssert.AreEqual(floor.Neighbors(A), oni.Neighbors(A));
            CollectionAssert.DoesNotContain(oni.Neighbors(C), A);

            doors.SetCracked(A, 0, true);
            CollectionAssert.Contains(oni.Neighbors(A), C, "the wall to c is a way now");
            CollectionAssert.Contains(oni.Neighbors(C), A, "from the other side too");
            CollectionAssert.DoesNotContain(floor.Neighbors(A), C, "the floor still calls it a wall");
            Assert.IsTrue(oni.TryGetNeighbor(A, 0, out RoomId across));
            Assert.AreEqual(C, across);
            Assert.IsFalse(floor.TryGetNeighbor(A, 0, out _));

            Assert.IsTrue(RoomPathing.TryNextStep(oni, C, B, out RoomId step), "c to b goes through a, by the crack");
            Assert.AreEqual(A, step);
            Assert.IsFalse(RoomPathing.TryNextStep(floor, C, B, out _), "the floor has no way");
        }

        [Test]
        public void ItSeesWhatTheFloorDoesAfterARefreshAndABreak()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B, C });
            doors[A, 5] = EdgeDoorKind.Swing;
            ArrangedLayout floor = new ArrangedLayout(new FloorArrangement(doors.Rooms), doors);
            OniWayLayout oni = new OniWayLayout(floor);
            doors.SetCracked(A, 0, true);
            Assert.AreEqual(2, oni.Neighbors(A).Count);

            // The wall breaks: the crack mark goes, the edge becomes a hole, the floor is refreshed; still one neighbour c, not two.
            doors.SetCracked(A, 0, false);
            doors[A, 0] = EdgeDoorKind.Hole;
            floor.Refresh();
            Assert.AreEqual(2, oni.Neighbors(A).Count);
            CollectionAssert.AreEquivalent(floor.Neighbors(A), oni.Neighbors(A));

            // A door built over the crack: the floor's own answer, once.
            doors.SetCracked(B, 1, true);
            doors[B, 1] = EdgeDoorKind.Swing;
            floor.Refresh();
            CollectionAssert.AreEquivalent(floor.Neighbors(B), oni.Neighbors(B));
        }

        [Test]
        public void ACrackFacingNothingIsNotANeighbour()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B });
            doors.SetCracked(B, 4, true);
            OniWayLayout oni = new OniWayLayout(new ArrangedLayout(new FloorArrangement(doors.Rooms), doors));
            Assert.AreEqual(0, oni.Neighbors(B).Count);
        }
    }
}
