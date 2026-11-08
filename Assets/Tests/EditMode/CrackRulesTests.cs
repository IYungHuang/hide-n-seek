using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class CrackRulesTests
    {
        // Cells: a (0,0), b (1,0), c (0,1) touch each other. a edge 5 faces b (b edge 2 faces a), a edge 0 faces c (c edge 3 faces a),
        // b edge 1 faces c (c edge 4 faces b).
        private static readonly RoomId A = new RoomId(0, 0);
        private static readonly RoomId B = new RoomId(1, 0);
        private static readonly RoomId C = new RoomId(0, 1);

        private sealed class FixedFloat : IRandom
        {
            private readonly float value;
            public FixedFloat(float value) { this.value = value; }
            public int NextInt(int maxExclusive) => 0;
            public int NextInt(int minInclusive, int maxExclusive) => minInclusive;
            public float NextFloat() => value;
        }

        private static ArrangedLayout LayoutOf(RoomDoors doors) => new ArrangedLayout(new FloorArrangement(doors.Rooms), doors);

        [Test]
        public void FiveKicksBreakAWall()
        {
            Assert.GreaterOrEqual(CrackRules.Damage(CrackRules.KickMomentum) * 5f, CrackRules.WallStrength);
            Assert.Less(CrackRules.Damage(CrackRules.KickMomentum) * 4f, CrackRules.WallStrength);
        }

        [Test]
        public void ABlowUnderTheFloorDoesNothing()
        {
            Assert.AreEqual(0f, CrackRules.Damage(CrackRules.MomentumFloor));
            Assert.AreEqual(0f, CrackRules.Damage(CrackRules.MomentumFloor - 1f));
            Assert.AreEqual(0f, CrackRules.Damage(-5f));
            Assert.AreEqual(10f, CrackRules.Damage(CrackRules.MomentumFloor + 10f), 1e-4f);
        }

        [Test]
        public void ACrackIsAWayForThePlayerAndTheOni()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B, C });
            doors[A, 5] = EdgeDoorKind.Swing;
            ArrangedLayout layout = LayoutOf(doors);
            Assert.AreEqual(2, ArrangementConnectivity.RoomsThatReach(layout, doors, A).Count, "c is cut off");
            Assert.IsFalse(DoorFates.OnisCanReachEverywhere(layout, doors));

            doors.SetCracked(A, 0, true);
            layout.Refresh();
            Assert.AreEqual(3, ArrangementConnectivity.RoomsThatReach(layout, doors, A).Count);
            Assert.IsTrue(ArrangementConnectivity.CanWalk(doors, layout.Edges(A)[0]));
            Assert.IsTrue(ArrangementConnectivity.CanWalk(doors, layout.Edges(C)[3]), "from the other side too");
            Assert.IsTrue(DoorFates.OnisCanReachEverywhere(layout, doors), "an oni breaks the crack down (D-082), so c is not cut off");
            Assert.IsTrue(DoorFates.CanOniWalk(doors, layout.Edges(A)[0]));
        }

        [Test]
        public void TheLayoutStillCallsACrackAWall()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B, C });
            doors.SetCracked(A, 0, true);
            ArrangedLayout layout = LayoutOf(doors);
            Assert.AreEqual(EdgeState.Wall, layout.Edges(A)[0].State);
            Assert.AreEqual(EdgeState.Wall, layout.Edges(C)[3].State);
            CollectionAssert.DoesNotContain(layout.Neighbors(A), C);
            Assert.IsFalse(layout.TryGetNeighbor(A, 0, out _));
        }

        [Test]
        public void ACrackFacingNothingIsNoWay()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B });
            doors[A, 5] = EdgeDoorKind.Swing;
            doors.SetCracked(B, 4, true);
            ArrangedLayout layout = LayoutOf(doors);
            Assert.IsNull(layout.Edges(B)[4].Across);
            Assert.IsFalse(ArrangementConnectivity.CanWalk(doors, layout.Edges(B)[4]));
        }

        [Test]
        public void ACrackBesideAnExitGateIsNoWay()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B });
            doors[B, 2] = EdgeDoorKind.Exit;
            doors.SetCracked(A, 5, true);
            ArrangedLayout layout = LayoutOf(doors);
            Assert.IsFalse(ArrangementConnectivity.CanWalk(doors, layout.Edges(A)[5]));
        }

        [Test]
        public void RepairCracksWhenAsked()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B, C });
            doors[A, 5] = EdgeDoorKind.Swing;
            ArrangedLayout layout = LayoutOf(doors);
            IReadOnlyList<(RoomId Room, int LocalEdge)> opened = ArrangementConnectivity.Repair(layout, doors, A, new SeededRandom(3UL), true);
            Assert.AreEqual(0, opened.Count, "no new door");
            Assert.AreEqual(3, ArrangementConnectivity.RoomsThatReach(layout, doors, A).Count);
            int marks = 0;
            foreach (RoomId room in doors.Rooms)
            {
                for (int local = 0; local < 6; local++)
                {
                    Assert.AreEqual(room.Equals(A) && local == 5 ? EdgeDoorKind.Swing : EdgeDoorKind.None, doors[room, local]);
                    marks += doors.Cracked(room, local) ? 1 : 0;
                }
            }

            Assert.AreEqual(1, marks);
        }

        [Test]
        public void RepairStillBuildsDoorsByDefault()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B, C });
            doors[A, 5] = EdgeDoorKind.Swing;
            ArrangedLayout layout = LayoutOf(doors);
            IReadOnlyList<(RoomId Room, int LocalEdge)> opened = ArrangementConnectivity.Repair(layout, doors, A, new SeededRandom(3UL));
            Assert.AreEqual(1, opened.Count);
            Assert.AreEqual(3, ArrangementConnectivity.RoomsThatReach(layout, doors, A).Count);
            foreach (RoomId room in doors.Rooms)
            {
                for (int local = 0; local < 6; local++)
                {
                    Assert.IsFalse(doors.Cracked(room, local));
                }
            }
        }

        [Test]
        public void ExtraCracksOnlyOnWallsWithARoomAcross()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B, C });
            doors[A, 0] = EdgeDoorKind.Swing; // a-c has a door: not a wall
            ArrangedLayout layout = LayoutOf(doors);
            IReadOnlyList<(RoomId Room, int LocalEdge)> cracks = CrackRules.ExtraCracks(layout, doors, new FixedFloat(0f));
            Assert.AreEqual(2, cracks.Count, "a-b and b-c: walls with a room across; a-c has a door, the rim faces nothing");
            CollectionAssert.DoesNotContain(cracks, (A, 0));
        }

        [Test]
        public void ExtraCracksRollEachWallOnce()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B, C });
            ArrangedLayout layout = LayoutOf(doors);
            RoomMove a = new RoomMove(A, new HexCell(0, 0), new HexCell(0, 0), 0, 0);
            RoomMove b = new RoomMove(B, new HexCell(1, 0), new HexCell(1, 0), 0, 0);
            IReadOnlyList<(RoomId Room, int LocalEdge)> cracks = CrackRules.ExtraCracks(layout, doors, new FixedFloat(0f));
            Assert.AreEqual(3, cracks.Count, "a-b, a-c and b-c once each");
            IReadOnlyList<(RoomId Room, int LocalEdge)> atTheChance = CrackRules.ExtraCracks(layout, doors, new FixedFloat(CrackRules.ExtraCrackChance));
            Assert.AreEqual(1, atTheChance.Count, "the chance is below, not at: no roll comes up, so the one wall every move cracks");
            Assert.AreEqual((A, 0), atTheChance[0], "the one the random picks (here the first)");
        }

        [Test]
        public void AWallTheRepairCrackedCountsAsTheMovesOne()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B, C });
            ArrangedLayout layout = LayoutOf(doors);
            RoomMove a = new RoomMove(A, new HexCell(0, 0), new HexCell(0, 0), 0, 0);
            RoomMove b = new RoomMove(B, new HexCell(1, 0), new HexCell(1, 0), 0, 0);
            Assert.AreEqual(0, CrackRules.ExtraCracks(layout, doors, new FixedFloat(CrackRules.ExtraCrackChance), 1).Count,
                "no roll came up, but the repair already cracked one this move");
        }

        [Test]
        public void EveryMoveCracksAtLeastOneWall()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B, C });
            ArrangedLayout layout = LayoutOf(doors);
            RoomMove[] moves =
            {
                new RoomMove(A, new HexCell(0, 0), new HexCell(0, 0), 0, 0),
                new RoomMove(B, new HexCell(1, 0), new HexCell(1, 0), 0, 0),
            };
            int rolledNone = 0;
            for (ulong seed = 1; seed <= 200; seed++)
            {
                IReadOnlyList<(RoomId Room, int LocalEdge)> cracks = CrackRules.ExtraCracks(layout, doors, SeededRandom.Derive(seed, 0xC40000UL));
                Assert.GreaterOrEqual(cracks.Count, 1, "seed " + seed);
                if (cracks.Count == 1)
                {
                    rolledNone++;
                }
            }

            Assert.Greater(rolledNone, 0, "the rule is what gave some of them their one");

            // Nothing to crack: every wall has a door, so nothing is made up.
            RoomDoors open = new RoomDoors(new[] { A, B, C });
            open[A, 5] = EdgeDoorKind.Swing;
            open[A, 0] = EdgeDoorKind.Swing;
            open[C, 4] = EdgeDoorKind.Swing;
            Assert.AreEqual(0, CrackRules.ExtraCracks(LayoutOf(open), open, new SeededRandom(1UL)).Count);
        }

        [Test]
        public void AnOniBlowIsAFactorOfAKick()
        {
            float kick = CrackRules.Damage(CrackRules.KickMomentum);
            Assert.AreEqual(kick, CrackRules.Damage(CrackRules.OniBlowMomentum(1f)), 1e-3f);
            Assert.AreEqual(2f * kick, CrackRules.Damage(CrackRules.OniBlowMomentum(2f)), 1e-3f);
            Assert.GreaterOrEqual(5f * kick, CrackRules.WallStrength);
            Assert.Less(4f * kick, CrackRules.WallStrength, "an ordinary oni needs five blows");
            Assert.GreaterOrEqual(3f * 2f * kick, CrackRules.WallStrength);
            Assert.Less(2f * 2f * kick, CrackRules.WallStrength, "a Breaker needs three");
        }

        [Test]
        public void ExtraCracksAreTheSameForTheSameSeed()
        {
            RoomDoors doors = new RoomDoors(new[] { A, B, C });
            ArrangedLayout layout = LayoutOf(doors);
            RoomMove[] moves =
            {
                new RoomMove(A, new HexCell(0, 0), new HexCell(0, 0), 0, 0),
                new RoomMove(B, new HexCell(1, 0), new HexCell(1, 0), 0, 0),
            };
            int total = 0;
            for (ulong seed = 1; seed <= 40; seed++)
            {
                IReadOnlyList<(RoomId Room, int LocalEdge)> first = CrackRules.ExtraCracks(layout, doors, SeededRandom.Derive(seed, 0xC40000UL));
                IReadOnlyList<(RoomId Room, int LocalEdge)> second = CrackRules.ExtraCracks(layout, doors, SeededRandom.Derive(seed, 0xC40000UL));
                CollectionAssert.AreEqual(first, second);
                total += first.Count;
            }

            Assert.Greater(total, 0, "some seed cracks something");
            Assert.Less(total, 40 * 3, "not every seed cracks everything");
        }

        [Test]
        public void TheKickBlowLandsInsideTheCycleAndTheSoleReachCoversTheBand()
        {
            Assert.That(CrackRules.KickHitSeconds, Is.GreaterThan(0.2f).And.LessThan(CrackRules.KickSeconds * 0.5f), "the boot is at the wall in the first half of the cycle");
            Assert.AreEqual(13f / 30f, CrackRules.KickHitSeconds, 1e-6f, "13 frames into the 30 fps clip (survivor_kick.py)");
            Assert.Greater(CrackRules.KickReach, CrackRules.KickBand + 0.5f);
            Assert.Less(CrackRules.KickStepIn, 0.3f, "a step in, not a walk");
        }
    }
}
