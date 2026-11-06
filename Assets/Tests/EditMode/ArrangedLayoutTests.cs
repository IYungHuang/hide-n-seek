using System;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class ArrangedLayoutTests
    {
        /// <summary>Doors the way the generator's maze has them: one swing door per open edge, on the room that comes first.</summary>
        internal static RoomDoors DoorsOf(MazeTopology maze)
        {
            RoomDoors doors = new RoomDoors(maze.Rooms);
            foreach (KeyValuePair<MazeEdge, MazeEdgeKind> pair in maze.Edges)
            {
                if (pair.Value != MazeEdgeKind.OpenDoor)
                {
                    continue;
                }

                int edge = HexCell.Of(pair.Key.RoomA).EdgeToward(HexCell.Of(pair.Key.RoomB));
                Assert.GreaterOrEqual(edge, 0);
                doors[pair.Key.RoomA, edge] = EdgeDoorKind.Swing;
            }

            return doors;
        }

        internal static void AssertAnswersLikeTheMaze(MazeTopology maze, ArrangedLayout layout)
        {
            CollectionAssert.AreEqual(maze.Rooms, layout.Rooms);
            foreach (RoomId room in maze.Rooms)
            {
                Assert.IsTrue(layout.Contains(room));
                CollectionAssert.AreEqual(maze.Neighbors(room), layout.Neighbors(room), "neighbours of " + room);
                for (int edge = -1; edge <= 6; edge++)
                {
                    bool expected = maze.TryGetNeighbor(room, edge, out RoomId wantNeighbor);
                    bool actual = layout.TryGetNeighbor(room, edge, out RoomId gotNeighbor);
                    Assert.AreEqual(expected, actual, room + " edge " + edge);
                    if (expected)
                    {
                        Assert.AreEqual(wantNeighbor, gotNeighbor);
                    }
                }

                foreach (RoomId via in maze.Rooms)
                {
                    bool expected = maze.TryContinue(room, via, out RoomId wantNext);
                    bool actual = layout.TryContinue(room, via, out RoomId gotNext);
                    Assert.AreEqual(expected, actual, room + " via " + via);
                    if (expected)
                    {
                        Assert.AreEqual(wantNext, gotNext);
                    }
                }
            }

            Assert.IsFalse(layout.Contains(new RoomId(99, 99)));
        }

        [Test]
        public void UntouchedItAnswersLikeTheMazeTopology()
        {
            ProceduralHoneycombGenerator generator = new ProceduralHoneycombGenerator();
            for (ulong seed = 1; seed <= 20; seed++)
            {
                MazeTopology maze = generator.Generate(MazeGenParams.Default(4, 4, seed));
                ArrangedLayout layout = new ArrangedLayout(new FloorArrangement(maze.Rooms), DoorsOf(maze));
                AssertAnswersLikeTheMaze(maze, layout);
            }
        }

        [Test]
        public void TurningARoomTurnsItsDoors()
        {
            RoomId a = new RoomId(0, 0);
            RoomId east = new RoomId(1, 0);
            RoomId north = new RoomId(0, 1);
            List<RoomId> rooms = new List<RoomId> { a, east, north };
            FloorArrangement arrangement = new FloorArrangement(rooms);
            RoomDoors doors = new RoomDoors(rooms);
            doors[a, 5] = EdgeDoorKind.Swing;
            ArrangedLayout layout = new ArrangedLayout(arrangement, doors);
            Assert.IsTrue(layout.TryGetNeighbor(a, 5, out RoomId across));
            Assert.AreEqual(east, across);
            Assert.IsFalse(layout.TryGetNeighbor(a, 0, out _));

            arrangement.Place(a, arrangement.CellOf(a), 1);
            layout.Refresh();
            Assert.AreEqual(0, arrangement.WorldEdge(a, 5));
            Assert.AreEqual(5, arrangement.LocalEdge(a, 0));
            Assert.IsFalse(layout.TryGetNeighbor(a, 5, out _), "the old east neighbour is no longer reached");
            Assert.IsTrue(layout.TryGetNeighbor(a, 0, out across));
            Assert.AreEqual(north, across);
            CollectionAssert.AreEqual(new[] { north }, layout.Neighbors(a));
            CollectionAssert.AreEqual(new[] { a }, layout.Neighbors(north));
            Assert.AreEqual(EdgeState.Wall, layout.Edges(a)[4].State, "the door's old neighbour has no door of its own");
        }

        [Test]
        public void ADoorOnEitherSideOpensTheEdge()
        {
            RoomId a = new RoomId(0, 0);
            RoomId b = new RoomId(1, 0);
            RoomDoors doors = new RoomDoors(new[] { a, b });
            doors[a, 5] = EdgeDoorKind.Swing;
            ArrangedLayout layout = new ArrangedLayout(new FloorArrangement(new[] { a, b }), doors);
            ResolvedEdge ea = layout.Edges(a)[5];
            ResolvedEdge eb = layout.Edges(b)[2];
            Assert.AreEqual(EdgeState.Open, ea.State);
            Assert.AreEqual(EdgeState.Open, eb.State);
            Assert.IsTrue(ea.HostsDoor);
            Assert.IsFalse(eb.HostsDoor);
            Assert.AreEqual(b, ea.Across);
            Assert.AreEqual(2, ea.AcrossLocalEdge);
            Assert.AreEqual(5, eb.AcrossLocalEdge);
        }

        [Test]
        public void TwoDoorsOnOneEdgeHostTheLowerId()
        {
            RoomId a = new RoomId(0, 0);
            RoomId b = new RoomId(1, 0);
            RoomDoors doors = new RoomDoors(new[] { a, b });
            doors[a, 5] = EdgeDoorKind.Swing;
            doors[b, 2] = EdgeDoorKind.Swing;
            ArrangedLayout layout = new ArrangedLayout(new FloorArrangement(new[] { a, b }), doors);
            Assert.AreEqual(EdgeState.Open, layout.Edges(a)[5].State);
            Assert.IsTrue(layout.Edges(a)[5].HostsDoor);
            Assert.IsFalse(layout.Edges(b)[2].HostsDoor);
        }

        [Test]
        public void ASpecialDoorMeetingASwingDoorStaysTheSpecialOne()
        {
            RoomId a = new RoomId(0, 0);
            RoomId b = new RoomId(1, 0);
            foreach (EdgeDoorKind special in new[] { EdgeDoorKind.Turnstile, EdgeDoorKind.Rollup, EdgeDoorKind.Bulkhead })
            {
                // The special door on the higher id, the swing door on the lower: the lower id alone would have hidden it.
                RoomDoors doors = new RoomDoors(new[] { a, b });
                doors[a, 5] = EdgeDoorKind.Swing;
                doors[b, 2] = special;
                ArrangedLayout layout = new ArrangedLayout(new FloorArrangement(new[] { a, b }), doors);
                Assert.IsTrue(layout.Edges(b)[2].HostsDoor, special.ToString());
                Assert.IsFalse(layout.Edges(a)[5].HostsDoor, special.ToString());

                // Two specials: back to the lower id.
                doors[a, 5] = special;
                layout.Refresh();
                Assert.IsTrue(layout.Edges(a)[5].HostsDoor);
                Assert.IsFalse(layout.Edges(b)[2].HostsDoor);
            }
        }

        [Test]
        public void ADoorFacingNothingIsSealed()
        {
            RoomId a = new RoomId(0, 0);
            RoomDoors doors = new RoomDoors(new[] { a });
            doors[a, 3] = EdgeDoorKind.Swing;
            doors[a, 1] = EdgeDoorKind.Exit;
            ArrangedLayout layout = new ArrangedLayout(new FloorArrangement(new[] { a }), doors);
            Assert.AreEqual(EdgeState.FacesNothing, layout.Edges(a)[3].State);
            Assert.AreEqual(EdgeState.FacesNothing, layout.Edges(a)[1].State, "an exit gate is not a way into a room");
            Assert.AreEqual(EdgeState.Wall, layout.Edges(a)[0].State);
            Assert.AreEqual(0, layout.Neighbors(a).Count);
            Assert.IsFalse(layout.TryGetNeighbor(a, 3, out _));
        }

        [Test]
        public void ContinuingFollowsCellsNotIds()
        {
            RoomId a = new RoomId(0, 0);
            RoomId m = new RoomId(1, 0);
            RoomId b = new RoomId(2, 0);
            RoomId x = new RoomId(0, 3);
            List<RoomId> rooms = new List<RoomId> { a, m, b, x };
            FloorArrangement arrangement = new FloorArrangement(rooms);
            RoomDoors doors = new RoomDoors(rooms);
            doors[a, 5] = EdgeDoorKind.Swing;
            doors[x, 5] = EdgeDoorKind.Swing;
            ArrangedLayout layout = new ArrangedLayout(arrangement, doors);
            Assert.IsFalse(layout.TryContinue(a, x, out _), "x is far away");

            arrangement.PlaceAll(new List<(RoomId, HexCell, int)> { (m, new HexCell(0, 3), 0), (x, new HexCell(1, 0), 0) });
            layout.Refresh();
            Assert.IsTrue(layout.TryContinue(a, x, out RoomId next));
            Assert.AreEqual(b, next);
            Assert.IsFalse(layout.TryContinue(a, m, out _));
            Assert.IsTrue(arrangement.TryRoomAt(new HexCell(1, 0), out RoomId there));
            Assert.AreEqual(x, there);
        }

        [Test]
        public void TwoRoomsOnOneCellThrow()
        {
            RoomId a = new RoomId(0, 0);
            RoomId b = new RoomId(1, 0);
            FloorArrangement arrangement = new FloorArrangement(new[] { a, b });
            Assert.Throws<InvalidOperationException>(() => arrangement.Place(b, arrangement.CellOf(a), 0));
            Assert.Throws<InvalidOperationException>(() =>
                arrangement.PlaceAll(new List<(RoomId, HexCell, int)> { (a, new HexCell(5, 5), 0), (b, new HexCell(5, 5), 0) }));
        }

        [Test]
        public void ACloneIsIndependent()
        {
            RoomId a = new RoomId(0, 0);
            FloorArrangement arrangement = new FloorArrangement(new[] { a });
            FloorArrangement copy = arrangement.Clone();
            copy.Place(a, new HexCell(3, 3), 2);
            Assert.AreEqual(new HexCell(0, 0), arrangement.CellOf(a));
            Assert.AreEqual(0, arrangement.TurnOf(a));
            Assert.AreEqual(2, copy.TurnOf(a));
            Assert.IsFalse(copy.TryRoomAt(new HexCell(0, 0), out _));
        }
    }
}
