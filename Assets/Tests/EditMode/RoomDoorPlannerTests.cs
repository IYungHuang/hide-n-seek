using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class RoomDoorPlannerTests
    {
        private static List<RoomId> Grid(int width, int height)
        {
            List<RoomId> rooms = new List<RoomId>();
            for (int r = 0; r < height; r++)
            {
                for (int q = 0; q < width; q++)
                {
                    rooms.Add(new RoomId(q, r));
                }
            }

            return rooms;
        }

        /// <summary>Rooms dealt onto the same cells in another order, each turned any way.</summary>
        private static void Shuffle(FloorArrangement arrangement, IRandom random)
        {
            List<HexCell> cells = arrangement.Rooms.Select(arrangement.CellOf).ToList();
            for (int i = cells.Count - 1; i > 0; i--)
            {
                int j = random.NextInt(i + 1);
                (cells[i], cells[j]) = (cells[j], cells[i]);
            }

            List<(RoomId, HexCell, int)> placements = new List<(RoomId, HexCell, int)>();
            for (int i = 0; i < cells.Count; i++)
            {
                placements.Add((arrangement.Rooms[i], cells[i], random.NextInt(6)));
            }

            arrangement.PlaceAll(placements);
        }

        private static (int Open, int Total) CountEdges(ArrangedLayout layout)
        {
            int open = 0;
            int total = 0;
            foreach (RoomId room in layout.Rooms)
            {
                foreach (ResolvedEdge edge in layout.Edges(room))
                {
                    if (!edge.Across.HasValue || !ArrangedLayout.IsLower(room, edge.Across.Value))
                    {
                        continue;
                    }

                    total++;
                    if (edge.State == EdgeState.Open)
                    {
                        open++;
                    }
                }
            }

            return (open, total);
        }

        [Test]
        public void AboutTwoEdgesInThreeEndUpOpen()
        {
            List<RoomId> rooms = Grid(4, 4);
            int open = 0;
            int total = 0;
            for (ulong seed = 1; seed <= 200; seed++)
            {
                RoomDoors doors = RoomDoorPlanner.Plan(rooms, new SeededRandom(seed));
                (int o, int t) = CountEdges(new ArrangedLayout(new FloorArrangement(rooms), doors));
                open += o;
                total += t;
            }

            double share = open / (double)total;
            Assert.That(share, Is.InRange(0.62, 0.71), "open share " + share);
        }

        [Test]
        public void TheDensityHoldsAfterRearranging()
        {
            List<RoomId> rooms = Grid(4, 4);
            int open = 0;
            int total = 0;
            for (ulong seed = 1; seed <= 200; seed++)
            {
                RoomDoors doors = RoomDoorPlanner.Plan(rooms, new SeededRandom(seed));
                FloorArrangement arrangement = new FloorArrangement(rooms);
                ArrangedLayout layout = new ArrangedLayout(arrangement, doors);
                IRandom random = new SeededRandom(seed * 7919UL);
                for (int move = 0; move < 50; move++)
                {
                    Shuffle(arrangement, random);
                    layout.Refresh();
                    (int o, int t) = CountEdges(layout);
                    open += o;
                    total += t;
                }
            }

            double share = open / (double)total;
            Assert.That(share, Is.InRange(0.62, 0.71), "open share after moving " + share);
        }

        [Test]
        public void AfterRepairEveryRoomReachesTheExit()
        {
            ProceduralHoneycombGenerator generator = new ProceduralHoneycombGenerator();
            (int W, int H)[] sizes = { (4, 4), (3, 5), (4, 5), (5, 5) };
            int repaired = 0;
            for (ulong seed = 1; seed <= 300; seed++)
            {
                (int w, int h) = sizes[seed % (ulong)sizes.Length];
                MazeTopology maze = generator.Generate(MazeGenParams.Default(w, h, seed));
                IRandom random = new SeededRandom(seed * 31UL);
                RoomDoors doors = RoomDoorPlanner.Plan(maze.Rooms, random);
                // Some of the doors are the awkward kinds.
                foreach (RoomId room in maze.Rooms)
                {
                    for (int edge = 0; edge < 6; edge++)
                    {
                        if (doors[room, edge] == EdgeDoorKind.None || random.NextInt(5) != 0)
                        {
                            continue;
                        }

                        switch (random.NextInt(3))
                        {
                            case 0:
                                doors[room, edge] = EdgeDoorKind.Turnstile;
                                break;
                            case 1:
                                doors[room, edge] = EdgeDoorKind.Bulkhead;
                                doors.SetLocked(room, edge, true);
                                break;
                            default:
                                doors[room, edge] = EdgeDoorKind.Rollup;
                                break;
                        }
                    }
                }

                FloorArrangement arrangement = new FloorArrangement(maze.Rooms);
                Shuffle(arrangement, random);
                ArrangedLayout layout = new ArrangedLayout(arrangement, doors);
                RoomId exit = maze.Rooms[random.NextInt(maze.Rooms.Count)];
                IReadOnlyList<(RoomId, int)> opened = ArrangementConnectivity.Repair(layout, doors, exit, random);
                repaired += opened.Count > 0 ? 1 : 0;
                Assert.AreEqual(maze.Rooms.Count, ArrangementConnectivity.RoomsThatReach(layout, doors, exit).Count, "seed " + seed);
            }

            Assert.Greater(repaired, 0, "the check should have had something to repair");
        }

        [Test]
        public void ALockedBulkheadDoesNotCountAsAWay()
        {
            RoomId a = new RoomId(0, 0);
            RoomId b = new RoomId(1, 0);
            RoomDoors doors = new RoomDoors(new[] { a, b });
            doors[a, 5] = EdgeDoorKind.Bulkhead;
            doors.SetLocked(a, 5, true);
            ArrangedLayout layout = new ArrangedLayout(new FloorArrangement(new[] { a, b }), doors);
            Assert.AreEqual(1, ArrangementConnectivity.RoomsThatReach(layout, doors, a).Count);
            IReadOnlyList<(RoomId, int)> opened = ArrangementConnectivity.Repair(layout, doors, a, new SeededRandom(1));
            Assert.AreEqual(0, opened.Count, "the door that stopped the way is broken, not replaced by a new one");
            Assert.AreEqual(2, ArrangementConnectivity.RoomsThatReach(layout, doors, a).Count);
            Assert.AreEqual(EdgeDoorKind.Bulkhead, doors[a, 5]);
            Assert.IsTrue(doors.StuckOpen(a, 5));
            Assert.IsFalse(doors.Locked(a, 5));

            // Once opened it is a way.
            RoomDoors unlocked = new RoomDoors(new[] { a, b });
            unlocked[a, 5] = EdgeDoorKind.Bulkhead;
            ArrangedLayout open = new ArrangedLayout(new FloorArrangement(new[] { a, b }), unlocked);
            Assert.AreEqual(2, ArrangementConnectivity.RoomsThatReach(open, unlocked, a).Count);
        }

        [Test]
        public void ATurnstileCountsOneWayOnly()
        {
            RoomId a = new RoomId(0, 0);
            RoomId b = new RoomId(1, 0);
            FloorArrangement arrangement = new FloorArrangement(new[] { a, b });

            // Hosted by b, going into a: from b the exit (a) is reached.
            RoomDoors forward = new RoomDoors(new[] { a, b });
            forward[b, 2] = EdgeDoorKind.Turnstile;
            ArrangedLayout layout = new ArrangedLayout(arrangement, forward);
            Assert.AreEqual(0, ArrangementConnectivity.Repair(layout, forward, a, new SeededRandom(1)).Count);

            // Hosted by a, going into b: nobody comes back from b.
            RoomDoors backward = new RoomDoors(new[] { a, b });
            backward[a, 5] = EdgeDoorKind.Turnstile;
            layout = new ArrangedLayout(arrangement, backward);
            Assert.AreEqual(1, ArrangementConnectivity.RoomsThatReach(layout, backward, a).Count);
            Assert.AreEqual(0, ArrangementConnectivity.Repair(layout, backward, a, new SeededRandom(1)).Count);
            Assert.AreEqual(2, ArrangementConnectivity.RoomsThatReach(layout, backward, a).Count);
            Assert.AreEqual(EdgeDoorKind.Hole, backward[a, 5], "the turnstile that stopped the way fell");
        }

        [Test]
        public void RepairOpensOnlyWhatItMust()
        {
            RoomId a = new RoomId(0, 0);
            RoomId b = new RoomId(1, 0);
            RoomId c = new RoomId(2, 0);
            List<RoomId> rooms = new List<RoomId> { a, b, c };
            RoomDoors doors = new RoomDoors(rooms);
            doors[a, 5] = EdgeDoorKind.Swing;
            doors[b, 5] = EdgeDoorKind.Swing;
            ArrangedLayout layout = new ArrangedLayout(new FloorArrangement(rooms), doors);
            Assert.AreEqual(0, ArrangementConnectivity.Repair(layout, doors, a, new SeededRandom(1)).Count, "already connected");

            // One room stranded: exactly one door, and it is on a wall the stranded room shares with one that reaches the exit.
            doors[b, 5] = EdgeDoorKind.None;
            layout.Refresh();
            IReadOnlyList<(RoomId Room, int LocalEdge)> opened = ArrangementConnectivity.Repair(layout, doors, a, new SeededRandom(1));
            Assert.AreEqual(1, opened.Count);
            Assert.AreEqual(c, opened[0].Room);
            Assert.AreEqual(3, ArrangementConnectivity.RoomsThatReach(layout, doors, a).Count);
        }

        [Test]
        public void TheSameSeedOpensTheSameDoors()
        {
            List<RoomId> rooms = Grid(4, 4);
            for (ulong seed = 1; seed <= 20; seed++)
            {
                RoomDoors one = RoomDoorPlanner.Plan(rooms, new SeededRandom(seed));
                RoomDoors two = RoomDoorPlanner.Plan(rooms, new SeededRandom(seed));
                foreach (RoomId room in rooms)
                {
                    for (int edge = 0; edge < 6; edge++)
                    {
                        Assert.AreEqual(one[room, edge], two[room, edge]);
                    }
                }

                FloorArrangement arrangement = new FloorArrangement(rooms);
                ArrangedLayout la = new ArrangedLayout(arrangement, one);
                ArrangedLayout lb = new ArrangedLayout(arrangement.Clone(), two);
                var ra = ArrangementConnectivity.Repair(la, one, rooms[5], new SeededRandom(seed));
                var rb = ArrangementConnectivity.Repair(lb, two, rooms[5], new SeededRandom(seed));
                CollectionAssert.AreEqual(ra, rb);
            }
        }

        [Test]
        public void FloorsOneAndTwoKeepTheirDoors()
        {
            ProceduralHoneycombGenerator generator = new ProceduralHoneycombGenerator();
            for (ulong seed = 1; seed <= 20; seed++)
            {
                MazeTopology maze = generator.Generate(MazeGenParams.Default(4, 4, seed));
                RoomDoors doors = RoomDoorPlanner.FromTopology(maze);
                ArrangedLayoutTests.AssertAnswersLikeTheMaze(maze, new ArrangedLayout(new FloorArrangement(maze.Rooms), doors));
            }
        }

        [Test]
        public void RimDoorsOnAStillFloorAddNoWay()
        {
            ProceduralHoneycombGenerator generator = new ProceduralHoneycombGenerator();
            for (ulong seed = 1; seed <= 20; seed++)
            {
                MazeTopology maze = generator.Generate(MazeGenParams.Default(4, 4, seed));
                RoomDoors doors = RoomDoorPlanner.FromTopology(maze);
                RoomDoorPlanner.AddRimDoors(doors, maze, SeededRandom.Derive(seed, 3UL));
                ArrangedLayoutTests.AssertAnswersLikeTheMaze(maze, new ArrangedLayout(new FloorArrangement(maze.Rooms), doors));
            }
        }

        [Test]
        public void RimDoorsComeAtTheSameChanceAndOnlyWhereNoRoomIs()
        {
            MazeTopology maze = new ProceduralHoneycombGenerator().Generate(MazeGenParams.Default(4, 4, 5UL));
            int rim = 0;
            int doorsOnRim = 0;
            for (ulong seed = 1; seed <= 200; seed++)
            {
                RoomDoors doors = RoomDoorPlanner.FromTopology(maze);
                RoomDoors same = RoomDoorPlanner.FromTopology(maze);
                RoomDoorPlanner.AddRimDoors(doors, maze, SeededRandom.Derive(seed, 3UL));
                RoomDoorPlanner.AddRimDoors(same, maze, SeededRandom.Derive(seed, 3UL));
                RoomDoors plain = RoomDoorPlanner.FromTopology(maze);
                foreach (RoomId room in maze.Rooms)
                {
                    for (int edge = 0; edge < 6; edge++)
                    {
                        Assert.AreEqual(doors[room, edge], same[room, edge], "the seed decides");
                        (int dq, int dr) = MazeTopology.EdgeOffsets[edge];
                        if (maze.Contains(new RoomId(room.Q + dq, room.R + dr)))
                        {
                            Assert.AreEqual(plain[room, edge], doors[room, edge], "an edge with a room across is the maze's");
                        }
                        else
                        {
                            rim++;
                            doorsOnRim += doors[room, edge] != EdgeDoorKind.None ? 1 : 0;
                        }
                    }
                }
            }

            Assert.AreEqual(RoomDoorPlanner.DoorChance, (float)doorsOnRim / rim, 0.03f);
        }
    }
}
