using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class DoorFatesTests
    {
        // Cells: a (0,0), b (1,0), c (0,1) touch each other. a edge 5 faces b (b edge 2 faces a), a edge 0 faces c (c edge 3 faces a),
        // b edge 1 faces c (c edge 4 faces b).
        private static readonly RoomId A = new RoomId(0, 0);
        private static readonly RoomId B = new RoomId(1, 0);
        private static readonly RoomId C = new RoomId(0, 1);

        private static RoomDoors Triangle() => new RoomDoors(new[] { A, B, C });

        private static ArrangedLayout LayoutOf(RoomDoors doors) => new ArrangedLayout(new FloorArrangement(doors.Rooms), doors);

        [Test]
        public void ATurnstileOnAMovedRoomFalls()
        {
            RoomId d = new RoomId(2, 0);
            RoomDoors doors = new RoomDoors(new[] { A, B, d });
            doors[d, 3] = EdgeDoorKind.Turnstile;
            FloorArrangement arrangement = new FloorArrangement(doors.Rooms);
            RoomMove move = new RoomMove(d, new HexCell(2, 0), new HexCell(1, 1), 0, 0);
            IReadOnlyList<(RoomId Room, int LocalEdge)> falling = DoorFates.TurnstilesThatWillFall(arrangement, doors, new[] { move });
            CollectionAssert.AreEqual(new[] { (d, 3) }, falling);
        }

        [Test]
        public void ATurnstileOnAStillRoomStands()
        {
            RoomDoors doors = Triangle();
            doors[A, 5] = EdgeDoorKind.Swing;
            doors[A, 0] = EdgeDoorKind.Swing;
            doors[B, 1] = EdgeDoorKind.Turnstile;
            FloorArrangement arrangement = new FloorArrangement(doors.Rooms);
            RoomMove turn = new RoomMove(C, new HexCell(0, 1), new HexCell(0, 1), 0, 2);
            Assert.AreEqual(0, DoorFates.TurnstilesThatWillFall(arrangement, doors, new[] { turn }).Count);

            ArrangedLayout layout = new ArrangedLayout(arrangement, doors);
            DoorFateResult result = DoorFates.AfterMove(layout, doors, new (RoomId, int)[0], new (RoomId, int)[0], 7UL, 0);
            Assert.AreEqual(0, result.Fallen.Count);
            Assert.AreEqual(EdgeDoorKind.Turnstile, doors[B, 1], "no need for the oni, so it stands");
        }

        [Test]
        public void AMoveThatChangesNothingDropsNothing()
        {
            RoomDoors doors = Triangle();
            doors[B, 1] = EdgeDoorKind.Turnstile;
            RoomMove same = new RoomMove(B, new HexCell(1, 0), new HexCell(1, 0), 2, 2);
            Assert.AreEqual(0, DoorFates.TurnstilesThatWillFall(new FloorArrangement(doors.Rooms), doors, new[] { same }).Count);
        }

        [Test]
        public void TurnstilesThatWillFallUsesTheNewArrangement()
        {
            // c's turnstile faces b, whose own turnstile faces back: b (the lower id) hosts, c's does not. Moved away from b, c's is the door its edge uses.
            RoomId c = new RoomId(2, 0);
            RoomDoors doors = new RoomDoors(new[] { A, B, c });
            doors[B, 5] = EdgeDoorKind.Turnstile;
            doors[c, 2] = EdgeDoorKind.Turnstile;
            FloorArrangement arrangement = new FloorArrangement(doors.Rooms);
            Assert.IsFalse(new ArrangedLayout(arrangement, doors).Edges(c)[2].HostsDoor);

            RoomMove move = new RoomMove(c, new HexCell(2, 0), new HexCell(1, 1), 0, 0);
            CollectionAssert.AreEqual(new[] { (c, 2) }, DoorFates.TurnstilesThatWillFall(arrangement, doors, new[] { move }));
        }

        [Test]
        public void AHoleIsWalkedBothWaysByPeopleAndOnis()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B });
            doors[A, 5] = EdgeDoorKind.Hole;
            ArrangedLayout layout = LayoutOf(doors);
            foreach ((RoomId room, int local) in new[] { (A, 5), (B, 2) })
            {
                ResolvedEdge edge = layout.Edges(room)[local];
                Assert.AreEqual(EdgeState.Open, edge.State);
                Assert.IsTrue(ArrangementConnectivity.CanWalk(doors, edge), room + " on foot");
                Assert.IsTrue(DoorFates.CanOniWalk(doors, edge), room + " by an oni");
            }

            Assert.IsTrue(DoorFates.OnisCanReachEverywhere(layout, doors));
        }

        [Test]
        public void AHoleFacingNothingIsNotAWayForAnyone()
        {
            RoomDoors doors = new RoomDoors(new[] { A });
            doors[A, 5] = EdgeDoorKind.Hole;
            ArrangedLayout layout = LayoutOf(doors);
            ResolvedEdge edge = layout.Edges(A)[5];
            Assert.AreEqual(EdgeState.FacesNothing, edge.State);
            Assert.IsFalse(ArrangementConnectivity.CanWalk(doors, edge));
            Assert.IsFalse(DoorFates.CanOniWalk(doors, edge));
        }

        [Test]
        public void ASwingDoorAcrossIsTheOneAHoleGivesWayTo()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B });
            doors[A, 5] = EdgeDoorKind.Hole;
            doors[B, 2] = EdgeDoorKind.Swing;
            ArrangedLayout layout = LayoutOf(doors);
            Assert.IsFalse(layout.Edges(A)[5].HostsDoor);
            Assert.IsTrue(layout.Edges(B)[2].HostsDoor);
        }

        [Test]
        public void AStuckOpenBulkheadIsAWayForPeopleAndOnisAndALockedOneIsNot()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B });
            doors[A, 5] = EdgeDoorKind.Bulkhead;
            doors.SetLocked(A, 5, true);
            ArrangedLayout layout = LayoutOf(doors);
            Assert.IsFalse(ArrangementConnectivity.CanWalk(doors, layout.Edges(A)[5]));
            Assert.IsFalse(DoorFates.CanOniWalk(doors, layout.Edges(A)[5]));
            doors.SetStuckOpen(A, 5, true);
            Assert.IsTrue(ArrangementConnectivity.CanWalk(doors, layout.Edges(A)[5]));
            Assert.IsTrue(DoorFates.CanOniWalk(doors, layout.Edges(B)[2]));
        }

        private static (RoomDoors Doors, List<(RoomId Room, int LocalEdge)> Cycled) ThousandGrates()
        {
            // 200 rooms three cells apart (none touches another), five roll-up grates each: 1000 doors, none of them a way anywhere.
            List<RoomId> rooms = new List<RoomId>();
            for (int i = 0; i < 200; i++)
            {
                rooms.Add(new RoomId(i * 3, 0));
            }

            RoomDoors doors = new RoomDoors(rooms);
            List<(RoomId, int)> cycled = new List<(RoomId, int)>();
            foreach (RoomId room in rooms)
            {
                for (int edge = 0; edge < 5; edge++)
                {
                    doors[room, edge] = EdgeDoorKind.Rollup;
                    cycled.Add((room, edge));
                }
            }

            return (doors, cycled);
        }

        [Test]
        public void AboutHalfTheCycledDoorsJam()
        {
            (RoomDoors doors, List<(RoomId Room, int LocalEdge)> cycled) = ThousandGrates();
            DoorFateResult result = DoorFates.AfterMove(LayoutOf(doors), doors, new (RoomId, int)[0], cycled, 12345UL, 0);
            Assert.AreEqual(1000, cycled.Count);
            Assert.That(result.Jammed.Count, Is.InRange(450, 550));
            foreach ((RoomId room, int edge) in result.Jammed)
            {
                Assert.IsTrue(doors.StuckOpen(room, edge));
            }
        }

        [Test]
        public void TheSameSeedJamsTheSameDoors()
        {
            (RoomDoors one, List<(RoomId Room, int LocalEdge)> cycled) = ThousandGrates();
            (RoomDoors two, _) = ThousandGrates();
            DoorFateResult a = DoorFates.AfterMove(LayoutOf(one), one, new (RoomId, int)[0], cycled, 99UL, 1);
            DoorFateResult b = DoorFates.AfterMove(LayoutOf(two), two, new (RoomId, int)[0], cycled, 99UL, 1);
            CollectionAssert.AreEqual(a.Jammed, b.Jammed);

            (RoomDoors three, _) = ThousandGrates();
            DoorFateResult other = DoorFates.AfterMove(LayoutOf(three), three, new (RoomId, int)[0], cycled, 99UL, 2);
            CollectionAssert.AreNotEqual(a.Jammed, other.Jammed, "another move rolls again");
        }

        [Test]
        public void ADoorsFateDoesNotDependOnTheOtherCycledDoors()
        {
            (RoomDoors full, List<(RoomId Room, int LocalEdge)> cycled) = ThousandGrates();
            (RoomDoors fewer, _) = ThousandGrates();
            DoorFateResult all = DoorFates.AfterMove(LayoutOf(full), full, new (RoomId, int)[0], cycled, 5UL, 0);
            List<(RoomId Room, int LocalEdge)> some = new List<(RoomId, int)>(cycled);
            some.RemoveRange(0, 400);
            some.RemoveAt(17);
            DoorFateResult part = DoorFates.AfterMove(LayoutOf(fewer), fewer, new (RoomId, int)[0], some, 5UL, 0);
            foreach ((RoomId room, int edge) in some)
            {
                Assert.AreEqual(all.Jammed.Contains((room, edge)), part.Jammed.Contains((room, edge)), room + " edge " + edge);
            }
        }

        [Test]
        public void RoomsCutOffBySpecialDoorsGetAWayForTheOni()
        {
            // a and b are joined by a swing door and have no other way out: a grate to c and a turnstile to d.
            RoomId d = new RoomId(2, 0);
            RoomDoors doors = new RoomDoors(new[] { A, B, C, d });
            doors[A, 5] = EdgeDoorKind.Swing;
            doors[A, 0] = EdgeDoorKind.Rollup;
            doors[B, 5] = EdgeDoorKind.Turnstile;
            ArrangedLayout layout = LayoutOf(doors);
            Assert.IsFalse(DoorFates.OnisCanReachEverywhere(layout, doors), "every room has a swing door, none reaches the others");

            DoorFateResult result = DoorFates.AtFloorStart(layout, doors, 3UL);
            Assert.IsTrue(DoorFates.OnisCanReachEverywhere(layout, doors));
            CollectionAssert.AreEqual(new[] { (A, 0) }, result.Jammed);
            CollectionAssert.AreEqual(new[] { (B, 5) }, result.Fallen);
        }

        [Test]
        public void TheBackstopPrefersACycledDoorOverATurnstile()
        {
            int viaBackstop = 0;
            for (ulong seed = 1; seed <= 40; seed++)
            {
                RoomDoors doors = Triangle();
                doors[A, 5] = EdgeDoorKind.Swing;
                doors[B, 1] = EdgeDoorKind.Rollup;
                doors[A, 0] = EdgeDoorKind.Turnstile;
                ArrangedLayout layout = LayoutOf(doors);
                DoorFateResult result = DoorFates.AfterMove(layout, doors, new (RoomId, int)[0], new[] { (B, 1) }, seed, 0);
                Assert.IsTrue(DoorFates.OnisCanReachEverywhere(layout, doors), "seed " + seed);
                CollectionAssert.AreEqual(new[] { (B, 1) }, result.Jammed, "seed " + seed);
                Assert.AreEqual(0, result.Fallen.Count, "seed " + seed);
                viaBackstop += result.JammedForTheOni;
            }

            Assert.Greater(viaBackstop, 0, "some seeds roll the grate intact, and then the backstop breaks it");
        }

        [Test]
        public void WithNoCycledDoorTheBackstopFellsATurnstile()
        {
            RoomDoors doors = Triangle();
            doors[A, 5] = EdgeDoorKind.Swing;
            doors[B, 1] = EdgeDoorKind.Rollup;
            doors[A, 0] = EdgeDoorKind.Turnstile;
            ArrangedLayout layout = LayoutOf(doors);
            DoorFateResult result = DoorFates.AfterMove(layout, doors, new (RoomId, int)[0], new (RoomId, int)[0], 1UL, 0);
            Assert.IsTrue(DoorFates.OnisCanReachEverywhere(layout, doors));
            CollectionAssert.AreEqual(new[] { (A, 0) }, result.Fallen);
            Assert.AreEqual(EdgeDoorKind.Hole, doors[A, 0]);
            Assert.AreEqual(0, result.Jammed.Count);
            Assert.AreEqual(1, result.FallenForTheOni);
        }

        [Test]
        public void WithNothingToBreakTheBackstopStopsWithoutThrowing()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B });
            ArrangedLayout layout = LayoutOf(doors);
            DoorFateResult result = null;
            Assert.DoesNotThrow(() => result = DoorFates.AfterMove(layout, doors, new (RoomId, int)[0], new (RoomId, int)[0], 1UL, 0));
            Assert.AreEqual(0, result.Fallen.Count + result.Jammed.Count);
            Assert.IsFalse(DoorFates.OnisCanReachEverywhere(layout, doors));
        }

        [Test]
        public void AtFloorStartOnlyDoesWhatTheOniNeeds()
        {
            RoomDoors doors = Triangle();
            doors[A, 5] = EdgeDoorKind.Swing;
            doors[A, 0] = EdgeDoorKind.Swing;
            doors[B, 1] = EdgeDoorKind.Rollup;
            doors.SetLocked(B, 1, false);
            ArrangedLayout layout = LayoutOf(doors);
            DoorFateResult result = DoorFates.AtFloorStart(layout, doors, 1UL);
            Assert.AreEqual(0, result.Fallen.Count);
            Assert.AreEqual(0, result.Jammed.Count);
            Assert.IsFalse(doors.StuckOpen(B, 1));
            Assert.AreEqual(EdgeDoorKind.Rollup, doors[B, 1]);
        }

        private static List<RoomId> Components(ArrangedLayout layout, RoomDoors doors, out int count)
        {
            HashSet<RoomId> seen = new HashSet<RoomId>();
            count = 0;
            foreach (RoomId start in layout.Rooms)
            {
                if (!seen.Add(start))
                {
                    continue;
                }

                count++;
                Stack<RoomId> open = new Stack<RoomId>();
                open.Push(start);
                while (open.Count > 0)
                {
                    RoomId room = open.Pop();
                    for (int e = 0; e < 6; e++)
                    {
                        ResolvedEdge edge = layout.Edges(room)[e];
                        if (DoorFates.CanOniWalk(doors, edge) && seen.Add(edge.Across.Value))
                        {
                            open.Push(edge.Across.Value);
                        }
                    }
                }
            }

            return new List<RoomId>(seen);
        }

        private static RoomDoors StillFloorWithSpecialDoors(ulong seed, out MazeTopology maze)
        {
            maze = new ProceduralHoneycombGenerator().Generate(MazeGenParams.Default(4, 4, seed));
            RoomDoors doors = RoomDoorPlanner.FromTopology(maze);
            IRandom random = SeededRandom.Derive(seed, 11UL);
            foreach (RoomId room in maze.Rooms)
            {
                for (int edge = 0; edge < 6; edge++)
                {
                    if (doors[room, edge] != EdgeDoorKind.Swing || random.NextInt(2) == 0)
                    {
                        continue;
                    }

                    switch (random.NextInt(3))
                    {
                        case 0:
                            doors[room, edge] = EdgeDoorKind.Turnstile;
                            break;
                        case 1:
                            doors[room, edge] = EdgeDoorKind.Rollup;
                            break;
                        default:
                            doors[room, edge] = EdgeDoorKind.Bulkhead;
                            doors.SetLocked(room, edge, true);
                            break;
                    }
                }
            }

            return doors;
        }

        [Test]
        public void OnAStillFloorACuttingSpecialDoorBecomesASwingDoor()
        {
            int floorsThatNeededIt = 0;
            for (ulong seed = 1; seed <= 60; seed++)
            {
                RoomDoors doors = StillFloorWithSpecialDoors(seed, out MazeTopology maze);
                RoomDoors twin = doors.Clone();
                ArrangedLayout layout = new ArrangedLayout(new FloorArrangement(maze.Rooms), doors);
                ArrangedLayout twinLayout = new ArrangedLayout(new FloorArrangement(maze.Rooms), twin);
                Components(layout, doors, out int pieces);
                RoomDoors before = doors.Clone();

                IReadOnlyList<(RoomId Room, int LocalEdge)> changed = DoorFates.OpenWaysOnAStillFloor(layout, doors, seed);
                Assert.IsTrue(DoorFates.OnisCanReachEverywhere(layout, doors), "seed " + seed);
                Assert.AreEqual(pieces - 1, changed.Count, "one door per piece joined, seed " + seed);
                foreach ((RoomId room, int edge) in changed)
                {
                    Assert.AreEqual(EdgeDoorKind.Swing, doors[room, edge]);
                    Assert.AreNotEqual(EdgeDoorKind.Swing, before[room, edge]);
                    Assert.IsFalse(doors.Locked(room, edge));
                }

                if (pieces == 1)
                {
                    foreach (RoomId room in maze.Rooms)
                    {
                        for (int edge = 0; edge < 6; edge++)
                        {
                            Assert.AreEqual(before[room, edge], doors[room, edge], "an oni with a way keeps every door, seed " + seed);
                        }
                    }
                }
                else
                {
                    floorsThatNeededIt++;
                }

                CollectionAssert.AreEqual(changed, DoorFates.OpenWaysOnAStillFloor(twinLayout, twin, seed), "the same seed changes the same doors");
            }

            Assert.Greater(floorsThatNeededIt, 0, "the check should have had something to change");
        }

        [Test]
        public void TheRepairNoLongerTurnsASpecialDoorIntoASwingDoor()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B });
            doors[A, 5] = EdgeDoorKind.Turnstile;
            ArrangedLayout layout = LayoutOf(doors);
            Assert.AreEqual(0, ArrangementConnectivity.Repair(layout, doors, A, new SeededRandom(1)).Count);
            Assert.AreEqual(EdgeDoorKind.Hole, doors[A, 5]);

            RoomDoors locked = new RoomDoors(new[] { A, B });
            locked[A, 5] = EdgeDoorKind.Bulkhead;
            locked.SetLocked(A, 5, true);
            layout = LayoutOf(locked);
            Assert.AreEqual(0, ArrangementConnectivity.Repair(layout, locked, A, new SeededRandom(1)).Count);
            Assert.AreEqual(EdgeDoorKind.Bulkhead, locked[A, 5]);
            Assert.IsTrue(locked.StuckOpen(A, 5));
            Assert.IsFalse(locked.Locked(A, 5));
        }

        [Test]
        public void CloneAndCopyFromCarryStuckOpen()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B });
            doors[A, 5] = EdgeDoorKind.Rollup;
            doors.SetStuckOpen(A, 5, true);
            RoomDoors clone = doors.Clone();
            Assert.IsTrue(clone.StuckOpen(A, 5));

            RoomDoors blank = new RoomDoors(new[] { A, B });
            blank.SetStuckOpen(B, 2, true);
            blank.CopyFrom(doors);
            Assert.IsTrue(blank.StuckOpen(A, 5));
            Assert.IsFalse(blank.StuckOpen(B, 2), "copying replaces what was there");
        }

        [Test]
        public void CanOniWalkCountsACrack()
        {
            RoomDoors doors = Triangle();
            doors[A, 5] = EdgeDoorKind.Swing;
            ArrangedLayout layout = LayoutOf(doors);
            Assert.IsFalse(DoorFates.CanOniWalk(doors, layout.Edges(A)[0]), "a plain wall");
            Assert.IsFalse(DoorFates.OnisCanReachEverywhere(layout, doors));

            doors.SetCracked(C, 3, true);
            Assert.IsTrue(DoorFates.CanOniWalk(doors, layout.Edges(A)[0]), "a crack on the other side counts from this one");
            Assert.IsTrue(DoorFates.CanOniWalk(doors, layout.Edges(C)[3]));
            Assert.IsTrue(DoorFates.OnisCanReachEverywhere(layout, doors));

            // A crack facing no room is no way.
            RoomDoors rim = new RoomDoors(new[] { A, B });
            rim.SetCracked(B, 4, true);
            Assert.IsFalse(DoorFates.CanOniWalk(rim, LayoutOf(rim).Edges(B)[4]));
        }
    }
}
