using System;
using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class ReconfigPlannerTests
    {
        private static readonly (int W, int H)[] Sizes = { (4, 4), (3, 5), (4, 5), (5, 5) };

        private static FloorArrangement Floor(int width, int height, ulong seed, bool carve)
        {
            MazeGenParams p = MazeGenParams.Default(width, height, seed);
            if (!carve)
            {
                p.CarveRatio = 0f;
            }

            MazeTopology maze = new ProceduralHoneycombGenerator().Generate(p);
            return new FloorArrangement(maze.Rooms, width, height);
        }

        private static void Apply(FloorArrangement arrangement, IReadOnlyList<RoomMove> moves)
        {
            arrangement.PlaceAll(moves.Select(m => (m.Room, m.To, m.ToTurn)).ToList());
        }

        /// <summary>A free edge of the room, if it has one: one that faces a cell no room stands on.</summary>
        private static int FreeLocalEdge(FloorArrangement arrangement, RoomId room)
        {
            for (int local = 0; local < 6; local++)
            {
                if (!arrangement.TryRoomAt(arrangement.CellOf(room).Step(arrangement.WorldEdge(room, local)), out _))
                {
                    return local;
                }
            }

            return -1;
        }

        // The test's own idea of two hexagons touching: corners of each, tested on every edge normal of both (not the planner's code).
        private static float Gap((float X, float Z, float Deg) a, (float X, float Z, float Deg) b)
        {
            float[][] ca = Corners(a);
            float[][] cb = Corners(b);
            float best = float.MinValue;
            foreach (float[][] poly in new[] { ca, cb })
            {
                for (int i = 0; i < 6; i++)
                {
                    float ex = poly[(i + 1) % 6][0] - poly[i][0];
                    float ez = poly[(i + 1) % 6][1] - poly[i][1];
                    float len = (float)Math.Sqrt(ex * ex + ez * ez);
                    float nx = ez / len;
                    float nz = -ex / len;
                    float minA = ca.Min(c => c[0] * nx + c[1] * nz), maxA = ca.Max(c => c[0] * nx + c[1] * nz);
                    float minB = cb.Min(c => c[0] * nx + c[1] * nz), maxB = cb.Max(c => c[0] * nx + c[1] * nz);
                    best = Math.Max(best, Math.Max(minB - maxA, minA - maxB));
                }
            }

            return best;
        }

        private static float[][] Corners((float X, float Z, float Deg) hex)
        {
            float[][] result = new float[6][];
            for (int k = 0; k < 6; k++)
            {
                double angle = (hex.Deg + 30 + 60 * k) * Math.PI / 180.0;
                result[k] = new[] { hex.X + 7.5f * (float)Math.Cos(angle), hex.Z + 7.5f * (float)Math.Sin(angle) };
            }

            return result;
        }

        [Test]
        public void AFloorThreeMoveIsMostlyTurns()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                FloorArrangement floor = Floor(4, 4, seed, carve: false);
                RoomId exit = floor.Rooms[0];
                IReadOnlyList<RoomMove> moves = ReconfigPlanner.Plan(floor, exit, FreeLocalEdge(floor, exit), new HashSet<RoomId>(), ReconfigAmount.For(3), new SeededRandom(seed));
                Assert.AreEqual(3, moves.Count);
                Assert.IsTrue(moves.All(m => m.From == m.To && m.FromTurn != m.ToTurn), "turns only");
                Assert.AreEqual(3, moves.Select(m => m.Room).Distinct().Count());
            }
        }

        [Test]
        public void ARingMovesSixRoomsOneStepRound()
        {
            int rings = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                FloorArrangement floor = Floor(4, 4, seed, carve: false);
                IReadOnlyList<RoomMove> moves = ReconfigPlanner.Plan(floor, new RoomId(-99, -99), 0, new HashSet<RoomId>(), new ReconfigAmount(0, 1, 0), new SeededRandom(seed));
                Assert.AreEqual(6, moves.Count);
                rings++;
                foreach (RoomMove move in moves)
                {
                    Assert.GreaterOrEqual(move.From.EdgeToward(move.To), 0, "one step");
                    Assert.IsTrue(moves.Any(o => o.From == move.To), "the cell it enters is left by the next room");
                }

                Assert.AreEqual(6, moves.Select(m => m.To).Distinct().Count());
            }

            Assert.AreEqual(20, rings);
        }

        [Test]
        public void NoMoveEverPutsTwoRoomsThroughEachOther()
        {
            int checkedMoves = 0;
            int slides = 0;
            int ringRooms = 0;
            for (ulong seed = 1; seed <= 300; seed++)
            {
                (int w, int h) = Sizes[seed % (ulong)Sizes.Length];
                FloorArrangement floor = Floor(w, h, seed, carve: true);
                int floorNumber = 3 + (int)(seed % 5);
                IRandom random = new SeededRandom(seed * 13UL);
                RoomId exit = floor.Rooms[random.NextInt(floor.Rooms.Count)];
                IReadOnlyList<RoomMove> moves = ReconfigPlanner.Plan(floor, exit, Math.Max(0, FreeLocalEdge(floor, exit)), new HashSet<RoomId>(), ReconfigAmount.For(floorNumber), random);
                (float X, float Z) middle = ReconfigPlanner.Middle(floor);
                Func<HexCell, (float X, float Z)> place = c => ReconfigPlanner.SpreadPlace(c, middle);
                for (int s = 0; s < 40; s++)
                {
                    float t = s / 39f;
                    List<(float X, float Z, float Deg)> poses = new List<(float, float, float)>();
                    foreach (RoomId room in floor.Rooms)
                    {
                        RoomMove move = moves.FirstOrDefault(m => m.Room == room);
                        if (moves.Any(m => m.Room == room))
                        {
                            (float x, float z, float yaw) = ReconfigPlanner.PoseAt(move, t, place);
                            poses.Add((x, z, -yaw));
                        }
                        else
                        {
                            (float x, float z) = place(floor.CellOf(room));
                            poses.Add((x, z, 60f * floor.TurnOf(room)));
                        }
                    }

                    for (int i = 0; i < poses.Count; i++)
                    {
                        for (int j = i + 1; j < poses.Count; j++)
                        {
                            Assert.Greater(Gap(poses[i], poses[j]), 0f, "seed " + seed + " rooms " + floor.Rooms[i] + " and " + floor.Rooms[j] + " at " + t);
                        }
                    }

                    checkedMoves++;
                }

                slides += moves.Count(m => m.From != m.To && !floor.TryRoomAt(m.To, out _));
                ringRooms += moves.Count(m => m.From != m.To && floor.TryRoomAt(m.To, out _));
            }

            Assert.Greater(slides, 0, "some seeds should have slid");
            Assert.Greater(ringRooms, 0, "some seeds should have run a ring");
            Assert.AreEqual(300 * 40, checkedMoves);
        }

        [Test]
        public void NoTwoRoomsEndOnOneCellAndTheFloorStaysInOnePiece()
        {
            for (ulong seed = 1; seed <= 300; seed++)
            {
                (int w, int h) = Sizes[seed % (ulong)Sizes.Length];
                FloorArrangement floor = Floor(w, h, seed, carve: true);
                IRandom random = new SeededRandom(seed * 17UL);
                RoomId exit = floor.Rooms[random.NextInt(floor.Rooms.Count)];
                IReadOnlyList<RoomMove> moves = ReconfigPlanner.Plan(floor, exit, Math.Max(0, FreeLocalEdge(floor, exit)), new HashSet<RoomId>(), ReconfigAmount.For(6), random);
                Assert.DoesNotThrow(() => Apply(floor, moves));
                Assert.IsTrue(floor.Rooms.All(r => floor.IsSlot(floor.CellOf(r))), "only cells of the floor's own grid");
                HashSet<HexCell> cells = new HashSet<HexCell>(floor.Rooms.Select(floor.CellOf));
                HashSet<HexCell> seen = new HashSet<HexCell> { cells.First() };
                Queue<HexCell> queue = new Queue<HexCell>(seen);
                while (queue.Count > 0)
                {
                    HexCell c = queue.Dequeue();
                    for (int e = 0; e < 6; e++)
                    {
                        if (cells.Contains(c.Step(e)) && seen.Add(c.Step(e)))
                        {
                            queue.Enqueue(c.Step(e));
                        }
                    }
                }

                Assert.AreEqual(cells.Count, seen.Count, "seed " + seed);
            }
        }

        [Test]
        public void TheExitAlwaysEndsFacingOutAcrossSeveralMoves()
        {
            int moved = 0;
            for (ulong seed = 1; seed <= 300; seed++)
            {
                (int w, int h) = Sizes[seed % (ulong)Sizes.Length];
                FloorArrangement floor = Floor(w, h, seed, carve: true);
                IRandom random = new SeededRandom(seed * 19UL);
                RoomId exit = floor.Rooms[random.NextInt(floor.Rooms.Count)];
                int exitEdge = FreeLocalEdge(floor, exit);
                if (exitEdge < 0)
                {
                    continue;
                }

                for (int move = 0; move < 3; move++)
                {
                    IReadOnlyList<RoomMove> moves = ReconfigPlanner.Plan(floor, exit, exitEdge, new HashSet<RoomId>(), ReconfigAmount.For(6), random);
                    moved += moves.Any(m => m.Room == exit) ? 1 : 0;
                    Apply(floor, moves);
                    HexCell face = floor.CellOf(exit).Step(floor.WorldEdge(exit, exitEdge));
                    Assert.IsFalse(floor.TryRoomAt(face, out RoomId there), "seed " + seed + " move " + move + ": the exit gate faces room " + there);
                }
            }

            Assert.Greater(moved, 0, "the exit room should sometimes have been moved");
        }

        [Test]
        public void ARoomWithAPassageNeverTurns()
        {
            for (ulong seed = 1; seed <= 100; seed++)
            {
                FloorArrangement floor = Floor(4, 4, seed, carve: true);
                IRandom random = new SeededRandom(seed);
                HashSet<RoomId> still = new HashSet<RoomId>(floor.Rooms.Where(_ => random.NextInt(2) == 0));
                RoomId exit = floor.Rooms[0];
                IReadOnlyList<RoomMove> moves = ReconfigPlanner.Plan(floor, exit, Math.Max(0, FreeLocalEdge(floor, exit)), still, ReconfigAmount.For(6), random);
                foreach (RoomMove move in moves.Where(m => still.Contains(m.Room)))
                {
                    Assert.AreEqual(move.FromTurn, move.ToTurn, "seed " + seed);
                }
            }
        }

        [Test]
        public void ASmallMapTakesWhatFits()
        {
            for (ulong seed = 1; seed <= 100; seed++)
            {
                FloorArrangement floor = Floor(3, 5, seed, carve: true);
                IReadOnlyList<RoomMove> moves = null;
                Assert.DoesNotThrow(() => moves = ReconfigPlanner.Plan(floor, floor.Rooms[0], 0, new HashSet<RoomId>(), new ReconfigAmount(2, 2, 3), new SeededRandom(seed)));
                int ringRooms = moves.Count(m => m.From != m.To && floor.TryRoomAt(m.To, out _));
                Assert.LessOrEqual(ringRooms, 12);
                Assert.AreEqual(0, ringRooms % 6);
                Assert.Greater(ReconfigPlanner.SmallestGap(floor, moves), 0f);
            }
        }

        [Test]
        public void TheSameSeedPlansTheSameMoves()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                FloorArrangement floor = Floor(4, 4, seed, carve: true);
                IReadOnlyList<RoomMove> one = ReconfigPlanner.Plan(floor, floor.Rooms[2], 0, new HashSet<RoomId>(), ReconfigAmount.For(6), new SeededRandom(seed));
                IReadOnlyList<RoomMove> two = ReconfigPlanner.Plan(floor, floor.Rooms[2], 0, new HashSet<RoomId>(), ReconfigAmount.For(6), new SeededRandom(seed));
                Assert.AreEqual(one.Count, two.Count);
                for (int i = 0; i < one.Count; i++)
                {
                    Assert.AreEqual(one[i].Room, two[i].Room);
                    Assert.AreEqual(one[i].To, two[i].To);
                    Assert.AreEqual(one[i].ToTurn, two[i].ToTurn);
                }
            }
        }

        [Test]
        public void ThePoseAtTheEndsIsTheSpreadPlaceAndATurnTakesTheShortWay()
        {
            Func<HexCell, (float X, float Z)> place = c => (c.Q * 10f, c.R * 10f);
            RoomMove move = new RoomMove(new RoomId(0, 0), new HexCell(0, 0), new HexCell(1, 0), 5, 1);
            Assert.AreEqual(2, move.TurnSteps, "5 -> 1 is two steps on, not four back");
            (float x0, float z0, float yaw0) = ReconfigPlanner.PoseAt(move, 0f, place);
            (float x1, float z1, float yaw1) = ReconfigPlanner.PoseAt(move, 1f, place);
            Assert.AreEqual(0f, x0, 1e-4f);
            Assert.AreEqual(10f, x1, 1e-4f);
            Assert.AreEqual(-300f, yaw0, 1e-3f, "turn 5 is Unity yaw -300");
            Assert.AreEqual(-420f, yaw1, 1e-3f, "and it keeps turning the same way to turn 7 (= 1)");
            Assert.AreEqual(-360f, ReconfigPlanner.PoseAt(move, 0.5f, place).YawDegrees, 1e-3f);
            Assert.AreEqual(0f, z0 + z1, 1e-4f);
        }
    }
}
