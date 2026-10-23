using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class BeliefMapTests
    {
        private readonly HoneycombLayout layout = new HoneycombLayout(4, 4);

        private BeliefMap NewMap() => new BeliefMap(layout);

        [Test]
        public void StartsUniform()
        {
            BeliefMap map = NewMap();
            Assert.AreEqual(1f, map.Total, 1e-4f);
            foreach (RoomId room in layout.Rooms)
            {
                Assert.AreEqual(1f / 16f, map[room], 1e-4f);
            }
        }

        [Test]
        public void CollapsePutsAllMassOnOneRoom()
        {
            BeliefMap map = NewMap();
            map.Collapse(new RoomId(2, 1));
            Assert.AreEqual(1f, map[new RoomId(2, 1)], 1e-4f);
            Assert.AreEqual(0f, map[new RoomId(0, 0)], 1e-4f);
            Assert.AreEqual(1f, map.Total, 1e-4f);
        }

        [Test]
        public void PullMovesTheRequestedShareHalfToTheRoomAndHalfToItsNeighbors()
        {
            BeliefMap map = NewMap();
            map.Collapse(new RoomId(0, 0));
            map.Pull(new RoomId(3, 3), 0.6f);

            // (3,3) is a corner with two neighbors: (2,3) and (3,2).
            Assert.AreEqual(0.3f, map[new RoomId(3, 3)], 1e-3f);
            Assert.AreEqual(0.15f, map[new RoomId(2, 3)], 1e-3f);
            Assert.AreEqual(0.15f, map[new RoomId(3, 2)], 1e-3f);
            Assert.AreEqual(0.4f, map[new RoomId(0, 0)], 1e-3f);
            Assert.AreEqual(1f, map.Total, 1e-4f);
        }

        [Test]
        public void DiffusionSpreadsMassToNeighborsAndKeepsTheTotalAtOne()
        {
            BeliefMap map = NewMap();
            RoomId center = new RoomId(1, 1);
            map.Collapse(center);
            map.Diffuse(1f, 0.3f, null, 0f);

            Assert.AreEqual(0.7f, map[center], 1e-3f);
            foreach (RoomId neighbor in layout.Neighbors(center))
            {
                Assert.AreEqual(0.05f, map[neighbor], 1e-3f);
            }

            for (int i = 0; i < 100; i++)
            {
                map.Diffuse(0.1f, 0.3f, null, 0f);
            }

            Assert.AreEqual(1f, map.Total, 1e-4f);
        }

        [Test]
        public void HabitsSkewDiffusionTowardTheFamiliarNeighbor()
        {
            RouteHabits habits = new RouteHabits();
            for (int i = 0; i < 10; i++)
            {
                habits.Record(new RoomId(1, 1), new RoomId(2, 1));
            }

            BeliefMap map = NewMap();
            map.Collapse(new RoomId(1, 1));
            map.Diffuse(1f, 0.3f, habits, 2f);

            float familiar = map[new RoomId(2, 1)];
            float other = map[new RoomId(1, 2)];
            Assert.Greater(familiar, other * 2f);
            Assert.AreEqual(1f, map.Total, 1e-4f);
        }

        [Test]
        public void ClearRemovesMassAndRedistributes()
        {
            BeliefMap map = NewMap();
            RoomId searched = new RoomId(1, 1);
            map.Clear(searched, 0.8f);

            Assert.Less(map[searched], 1f / 16f);
            Assert.Greater(map[new RoomId(3, 3)], 1f / 16f);
            Assert.AreEqual(1f, map.Total, 1e-4f);
        }

        [Test]
        public void ClearingAConcentratedRoomReallyLowersIt()
        {
            // All the mass is on one room: normalizing would put it straight back to 1, so the removed share must go elsewhere.
            BeliefMap map = NewMap();
            RoomId x = new RoomId(1, 1);
            map.Collapse(x);
            map.Clear(x, 0.8f);

            Assert.AreEqual(0.2f, map[x], 1e-3f);
            Assert.AreEqual(1f, map.Total, 1e-4f);
            foreach (RoomId neighbor in layout.Neighbors(x))
            {
                Assert.Greater(map[neighbor], 0.05f, "most of the removed mass moves on to the neighbors, where the player may have gone");
            }
        }

        [Test]
        public void NeighborMassSumsTheBeliefAroundARoom()
        {
            BeliefMap map = NewMap();
            map.Collapse(new RoomId(2, 1));
            Assert.AreEqual(0f, map.NeighborMass(new RoomId(2, 1)), 1e-4f);
            Assert.AreEqual(1f, map.NeighborMass(new RoomId(1, 1)), 1e-4f);
        }

        [Test]
        public void SingleRoomLayoutDoesNotThrow()
        {
            BeliefMap map = new BeliefMap(new HoneycombLayout(1, 1));
            RoomId only = new RoomId(0, 0);
            Assert.DoesNotThrow(() =>
            {
                map.Diffuse(1f, 0.3f, null, 0f);
                map.Pull(only, 0.6f);
                map.Clear(only, 0.8f);
            });
            Assert.AreEqual(1f, map[only], 1e-4f);
        }

        [Test]
        public void ResetReturnsToUniform()
        {
            BeliefMap map = NewMap();
            map.Collapse(new RoomId(0, 0));
            map.Reset();
            Assert.AreEqual(1f / 16f, map[new RoomId(3, 3)], 1e-4f);
        }
    }

    public class RouteHabitsTests
    {
        [Test]
        public void FrequencyIsTheShareOfTransitionsFromTheRoom()
        {
            RouteHabits habits = new RouteHabits();
            RoomId a = new RoomId(0, 0);
            RoomId b = new RoomId(1, 0);
            RoomId c = new RoomId(0, 1);
            habits.Record(a, b);
            habits.Record(a, b);
            habits.Record(a, b);
            habits.Record(a, c);

            Assert.AreEqual(0.75f, habits.Frequency(a, b), 1e-4f);
            Assert.AreEqual(0.25f, habits.Frequency(a, c), 1e-4f);
            Assert.AreEqual(0f, habits.Frequency(b, a));

            habits.Reset();
            Assert.AreEqual(0f, habits.Frequency(a, b));
        }
    }
}
