using System.Collections.Generic;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;

namespace HideNSeek.Tests
{
    /// <summary>
    /// How often the special doors break (D-081), measured with Core alone. The special doors are placed the way
    /// <c>GrayboxBootstrap.BuildWalls</c> picks them, minus its Unity-side details (breached doors are none on floors that move; the
    /// spawn-zone, exit and turnstile-direction rules are the same, the solvability check is "every room reaches the exit on foot"
    /// instead of its spawn-based one). Explicit: run by name, prints a table.
    /// </summary>
    public class DoorFatesSweep
    {
        private sealed class Tally
        {
            public int Floors;
            public int FloorsBrokenAtStart;
            public int BrokenAtStart;
            public int SpecialDoors;
            public int[] Cycled = new int[3];
            public int[] Rolled = new int[3];
            public int[] Fell = new int[3];
            public int[] ForcedJam = new int[3];
            public int[] ForcedFall = new int[3];
            public int[] Moves = new int[3];
            public int IntactAtEnd;
            public int FloorsWithNoIntactAtEnd;
            public int GratesAndBulkheadsAtStart;
            public int GratesAndBulkheadsIntactAtEnd;
            public int TurnstilesAtStart;
            public int TurnstilesIntactAtEnd;
        }

        [Test, Explicit("prints a table; run by name")]
        public void SweepFloors()
        {
            StringBuilder table = new StringBuilder();
            table.AppendLine("DOORFATES floor | floors | start needs a broken door | special doors/floor | per move (cycled, rolled jam, fell, forced jam, forced fall) | intact at the end");
            foreach (int floor in new[] { 3, 4, 6 })
            {
                Tally tally = new Tally();
                for (ulong seed = 1; seed <= 200; seed++)
                {
                    Run(floor, seed, tally);
                }

                table.Append("DOORFATES ").Append(floor).Append(" | ").Append(tally.Floors).Append(" | ")
                    .Append(tally.FloorsBrokenAtStart).Append("/").Append(tally.Floors).Append(" (").Append(tally.BrokenAtStart).Append(" doors) | ")
                    .Append((tally.SpecialDoors / (float)tally.Floors).ToString("0.00")).Append(" | ");
                for (int m = 0; m < ReconfigRules.CountFor(floor); m++)
                {
                    float n = Mathf.Max(1, tally.Moves[m]);
                    table.Append("move ").Append(m + 1).Append(": ")
                        .Append((tally.Cycled[m] / n).ToString("0.00")).Append(", ")
                        .Append((tally.Rolled[m] / n).ToString("0.00")).Append(", ")
                        .Append((tally.Fell[m] / n).ToString("0.00")).Append(", ")
                        .Append((tally.ForcedJam[m] / n).ToString("0.00")).Append(", ")
                        .Append((tally.ForcedFall[m] / n).ToString("0.00")).Append("; ");
                }

                table.Append("| intact special doors after the last move: ")
                    .Append((100f * tally.IntactAtEnd / Mathf.Max(1, tally.SpecialDoors)).ToString("0.0")).Append(" % of all, ")
                    .Append(tally.FloorsWithNoIntactAtEnd).Append(" floors with none left; grates+bulkheads intact ")
                    .Append(tally.GratesAndBulkheadsIntactAtEnd).Append("/").Append(tally.GratesAndBulkheadsAtStart).Append(" (")
                    .Append((100f * tally.GratesAndBulkheadsIntactAtEnd / Mathf.Max(1, tally.GratesAndBulkheadsAtStart)).ToString("0.0")).Append(" %), turnstiles standing ")
                    .Append(tally.TurnstilesIntactAtEnd).Append("/").Append(tally.TurnstilesAtStart);
                table.AppendLine();
            }

            Debug.Log(table.ToString());
        }

        /// <summary>
        /// How many walls crack per floor (D-082), Core alone, in the order the director does it: plan, place, repair with cracks,
        /// chance cracks of the rooms that moved, then the door fates.
        /// </summary>
        [Test, Explicit("prints a table; run by name")]
        public void SweepCracks()
        {
            StringBuilder table = new StringBuilder();
            table.AppendLine("CRACKS floor | floors | per move: moved rooms, cut-way cracks, chance cracks, walls rolled | per floor: cracks (min-max), floors with none");
            foreach (int floor in new[] { 3, 4, 5, 6, 8, 10, 12 })
            {
                int floors = 0, none = 0, total = 0, min = int.MaxValue, max = 0;
                int moveCount = ReconfigRules.CountFor(floor);
                int[] moved = new int[moveCount], cut = new int[moveCount], chance = new int[moveCount], rolledWalls = new int[moveCount];
                for (ulong seed = 1; seed <= 300; seed++)
                {
                    BuildFloor(floor, seed, out ulong runSeed, out MazeTopology maze, out FloorArrangement arrangement, out RoomDoors doors, out ArrangedLayout layout, out int exitEdge);
                    DoorFates.AtFloorStart(layout, doors, runSeed);
                    int onFloor = 0;
                    for (int move = 0; move < moveCount; move++)
                    {
                        IReadOnlyList<RoomMove> moves = ReconfigPlanner.Plan(arrangement, maze.ExitCoord, exitEdge, new HashSet<RoomId>(), ReconfigAmount.For(floor),
                            SeededRandom.Derive(runSeed, 0x5E0000UL + (ulong)move));
                        IReadOnlyList<(RoomId Room, int LocalEdge)> falling = DoorFates.TurnstilesThatWillFall(arrangement, doors, moves);
                        List<(RoomId, HexCell, int)> placements = new List<(RoomId, HexCell, int)>();
                        foreach (RoomMove m in moves)
                        {
                            placements.Add((m.Room, m.To, m.ToTurn));
                        }

                        arrangement.PlaceAll(placements);
                        layout.Refresh();
                        int before = CountCracked(doors);
                        ArrangementConnectivity.Repair(layout, doors, maze.ExitCoord, SeededRandom.Derive(runSeed, 0xA10000UL + (ulong)move), true);
                        int afterRepair = CountCracked(doors);
                        rolledWalls[move] += CountRollable(layout, doors);
                        IReadOnlyList<(RoomId Room, int LocalEdge)> extra = CrackRules.ExtraCracks(layout, doors, SeededRandom.Derive(runSeed, 0xC40000UL + (ulong)move), afterRepair - before);
                        foreach ((RoomId room, int local) in extra)
                        {
                            doors.SetCracked(room, local, true);
                        }

                        DoorFates.AfterMove(layout, doors, falling, new List<(RoomId, int)>(), runSeed, move);
                        moved[move] += moves.Count;
                        cut[move] += afterRepair - before;
                        chance[move] += extra.Count;
                        onFloor += afterRepair - before + extra.Count;
                    }

                    floors++;
                    total += onFloor;
                    none += onFloor == 0 ? 1 : 0;
                    min = Mathf.Min(min, onFloor);
                    max = Mathf.Max(max, onFloor);
                }

                table.Append("CRACKS ").Append(floor).Append(" | ").Append(floors).Append(" | ");
                for (int m = 0; m < moveCount; m++)
                {
                    float n = floors;
                    table.Append("move ").Append(m + 1).Append(": ").Append((moved[m] / n).ToString("0.0")).Append(", ")
                        .Append((cut[m] / n).ToString("0.00")).Append(", ").Append((chance[m] / n).ToString("0.00")).Append(", ")
                        .Append((rolledWalls[m] / n).ToString("0.0")).Append("; ");
                }

                table.Append("| ").Append((total / (float)floors).ToString("0.00")).Append(" (").Append(min).Append("-").Append(max).Append("), ")
                    .Append(none).Append("/").Append(floors);
                table.AppendLine();
            }

            Debug.Log(table.ToString());
        }

        private static int CountCracked(RoomDoors doors)
        {
            int count = 0;
            foreach (RoomId room in doors.Rooms)
            {
                for (int e = 0; e < 6; e++)
                {
                    count += doors.Cracked(room, e) ? 1 : 0;
                }
            }

            return count;
        }

        /// <summary>The walls <see cref="CrackRules.ExtraCracks"/> rolls for, with a certain roll (counted the same way).</summary>
        private static int CountRollable(ArrangedLayout layout, RoomDoors doors) =>
            CrackRules.ExtraCracks(layout, doors, new AlwaysLow()).Count;

        private sealed class AlwaysLow : IRandom
        {
            public float NextFloat() => 0f;
            public int NextInt(int maxExclusive) => 0;
            public int NextInt(int minInclusive, int maxExclusive) => minInclusive;
        }

        /// <summary>A floor as it begins: maze, arrangement, doors (exit and special doors placed), layout.</summary>
        private static void BuildFloor(int floor, ulong seed, out ulong runSeed, out MazeTopology maze, out FloorArrangement arrangement, out RoomDoors doors,
            out ArrangedLayout layout, out int exitEdge)
        {
            FloorState state = new FloorState(floor, seed);
            runSeed = state.FloorSeed;
            maze = (MazeTopology)new ProceduralHoneycombGenerator().Generate(new MazeGenParams
            {
                GridWidth = state.GridWidth,
                GridHeight = state.GridHeight,
                Seed = state.FloorSeed,
                CarveRatio = state.CarveRatio,
                LoopRatio = state.LoopRatio
            });
            arrangement = new FloorArrangement(maze.Rooms, state.GridWidth, state.GridHeight);
            doors = RoomDoorPlanner.Plan(maze.Rooms, SeededRandom.Derive(runSeed, 0xD00D0001UL));
            layout = new ArrangedLayout(arrangement, doors);
            ArrangementConnectivity.Repair(layout, doors, maze.ExitCoord, SeededRandom.Derive(runSeed, 0xD00D0002UL));

            exitEdge = -1;
            for (int e = 0; e < 6 && exitEdge < 0; e++)
            {
                (int dq, int dr) = MazeTopology.EdgeOffsets[e];
                if (!maze.Contains(new RoomId(maze.ExitCoord.Q + dq, maze.ExitCoord.R + dr)))
                {
                    exitEdge = e;
                }
            }

            if (exitEdge >= 0)
            {
                doors[maze.ExitCoord, exitEdge] = EdgeDoorKind.Exit;
                layout.Refresh();
            }

            PlaceSpecialDoors(layout, doors, maze, state.FloorNumber, new SeededRandom(runSeed ^ 0x0D00F4A1UL));
        }

        private static void Run(int floor, ulong seed, Tally tally)
        {
            BuildFloor(floor, seed, out ulong runSeed, out MazeTopology maze, out FloorArrangement arrangement, out RoomDoors doors, out ArrangedLayout layout, out int exitEdge);
            tally.Floors++;
            int special = CountSpecial(doors, out _);
            tally.SpecialDoors += special;
            tally.GratesAndBulkheadsAtStart += CountKind(doors, EdgeDoorKind.Rollup) + CountKind(doors, EdgeDoorKind.Bulkhead);
            tally.TurnstilesAtStart += CountKind(doors, EdgeDoorKind.Turnstile);

            DoorFateResult start = DoorFates.AtFloorStart(layout, doors, runSeed);
            int brokenAtStart = start.Fallen.Count + start.Jammed.Count;
            tally.BrokenAtStart += brokenAtStart;
            tally.FloorsBrokenAtStart += brokenAtStart > 0 ? 1 : 0;

            for (int move = 0; move < ReconfigRules.CountFor(floor); move++)
            {
                IReadOnlyList<RoomMove> moves = ReconfigPlanner.Plan(arrangement, maze.ExitCoord, exitEdge, new HashSet<RoomId>(), ReconfigAmount.For(floor),
                    SeededRandom.Derive(runSeed, 0x5E0000UL + (ulong)move));
                IReadOnlyList<(RoomId Room, int LocalEdge)> falling = DoorFates.TurnstilesThatWillFall(arrangement, doors, moves);

                // The alarm opens every grate and bulkhead door the layout shows that is not already broken.
                List<(RoomId Room, int LocalEdge)> cycled = new List<(RoomId, int)>();
                foreach (RoomId room in layout.Rooms)
                {
                    for (int e = 0; e < 6; e++)
                    {
                        EdgeDoorKind kind = doors[room, e];
                        ResolvedEdge edge = layout.Edges(room)[e];
                        if ((kind == EdgeDoorKind.Rollup || kind == EdgeDoorKind.Bulkhead) && !doors.StuckOpen(room, e) && edge.HostsDoor
                            && (edge.State == EdgeState.Open || edge.State == EdgeState.FacesNothing))
                        {
                            cycled.Add((room, e));
                        }
                    }
                }

                List<(RoomId, HexCell, int)> placements = new List<(RoomId, HexCell, int)>();
                foreach (RoomMove m in moves)
                {
                    placements.Add((m.Room, m.To, m.ToTurn));
                }

                arrangement.PlaceAll(placements);
                layout.Refresh();
                ArrangementConnectivity.Repair(layout, doors, maze.ExitCoord, SeededRandom.Derive(runSeed, 0xA10000UL + (ulong)move));
                DoorFateResult result = DoorFates.AfterMove(layout, doors, falling, cycled, runSeed, move);
                tally.Moves[move]++;
                tally.Cycled[move] += cycled.Count;
                tally.Rolled[move] += result.Jammed.Count - result.JammedForTheOni;
                tally.Fell[move] += result.Fallen.Count - result.FallenForTheOni;
                tally.ForcedJam[move] += result.JammedForTheOni;
                tally.ForcedFall[move] += result.FallenForTheOni;
            }

            tally.GratesAndBulkheadsIntactAtEnd += CountIntactKind(doors, EdgeDoorKind.Rollup) + CountIntactKind(doors, EdgeDoorKind.Bulkhead);
            tally.TurnstilesIntactAtEnd += CountKind(doors, EdgeDoorKind.Turnstile);
            int intact = CountIntact(doors);
            tally.IntactAtEnd += intact;
            tally.FloorsWithNoIntactAtEnd += intact == 0 ? 1 : 0;
        }

        private static int CountSpecial(RoomDoors doors, out int hole)
        {
            int count = 0;
            hole = 0;
            foreach (RoomId room in doors.Rooms)
            {
                for (int e = 0; e < 6; e++)
                {
                    EdgeDoorKind kind = doors[room, e];
                    count += kind == EdgeDoorKind.Turnstile || kind == EdgeDoorKind.Rollup || kind == EdgeDoorKind.Bulkhead ? 1 : 0;
                    hole += kind == EdgeDoorKind.Hole ? 1 : 0;
                }
            }

            return count;
        }

        private static int CountKind(RoomDoors doors, EdgeDoorKind kind)
        {
            int count = 0;
            foreach (RoomId room in doors.Rooms)
            {
                for (int e = 0; e < 6; e++)
                {
                    count += doors[room, e] == kind ? 1 : 0;
                }
            }

            return count;
        }

        private static int CountIntactKind(RoomDoors doors, EdgeDoorKind kind)
        {
            int count = 0;
            foreach (RoomId room in doors.Rooms)
            {
                for (int e = 0; e < 6; e++)
                {
                    count += doors[room, e] == kind && !doors.StuckOpen(room, e) ? 1 : 0;
                }
            }

            return count;
        }

        private static int CountIntact(RoomDoors doors)
        {
            int count = 0;
            foreach (RoomId room in doors.Rooms)
            {
                for (int e = 0; e < 6; e++)
                {
                    EdgeDoorKind kind = doors[room, e];
                    bool special = kind == EdgeDoorKind.Turnstile || kind == EdgeDoorKind.Rollup || kind == EdgeDoorKind.Bulkhead;
                    count += special && !doors.StuckOpen(room, e) ? 1 : 0;
                }
            }

            return count;
        }

        /// <summary>The bootstrap's choice of special doors (1 to 2 of each on floor 2 and up), written into <paramref name="doors"/> the way it writes them.</summary>
        private static void PlaceSpecialDoors(ArrangedLayout layout, RoomDoors doors, MazeTopology maze, int floor, IRandom rng)
        {
            RoomId spawn = maze.SpawnCoord;
            RoomId exit = maze.ExitCoord;
            Dictionary<RoomId, int> fromSpawn = Distances(layout, spawn);
            Dictionary<RoomId, int> fromExit = Distances(layout, exit);
            List<(RoomId A, RoomId B)> edges = new List<(RoomId, RoomId)>();
            List<int> turnstileable = new List<int>();
            List<int> general = new List<int>();
            HashSet<(RoomId, RoomId)> seen = new HashSet<(RoomId, RoomId)>();
            Dictionary<int, (RoomId from, RoomId to)> orientation = new Dictionary<int, (RoomId, RoomId)>();
            foreach (RoomId room in layout.Rooms)
            {
                for (int world = 0; world < 6; world++)
                {
                    if (!layout.TryGetNeighbor(room, world, out RoomId other) || !seen.Add((room, other)) || !seen.Add((other, room)))
                    {
                        continue;
                    }

                    int index = edges.Count;
                    edges.Add((room, other));
                    int dA = fromSpawn.TryGetValue(room, out int sa) ? sa : 0;
                    int dB = fromSpawn.TryGetValue(other, out int sb) ? sb : 0;
                    bool touchesSpawn = room == spawn || other == spawn;
                    bool spawnZone = touchesSpawn || (dA <= 1 && dB <= 1);
                    bool touchesExit = room == exit || other == exit;
                    if (spawnZone)
                    {
                        continue;
                    }

                    if (!touchesExit)
                    {
                        general.Add(index);
                    }

                    if (!touchesExit && dA != dB)
                    {
                        RoomId from = dA < dB ? room : other;
                        RoomId to = from == room ? other : room;
                        int dExitFrom = fromExit.TryGetValue(from, out int ef) ? ef : 0;
                        int dExitTo = fromExit.TryGetValue(to, out int et) ? et : 0;
                        if (layout.Neighbors(to).Count >= 2 && dExitTo <= dExitFrom)
                        {
                            turnstileable.Add(index);
                            orientation[index] = (from, to);
                        }
                    }
                }
            }

            List<int> turnstiles = Pick(turnstileable, floor, rng, null);
            List<int> grates = Pick(general, floor, rng, turnstiles);
            List<int> bulkheadPool = general.FindAll(i => !grates.Contains(i) && !turnstiles.Contains(i));
            List<int> bulkheads = Pick(bulkheadPool, floor, rng, null);

            Assign(layout, doors, edges, turnstiles, EdgeDoorKind.Turnstile, orientation);
            Assign(layout, doors, edges, grates, EdgeDoorKind.Rollup, null);
            Assign(layout, doors, edges, bulkheads, EdgeDoorKind.Bulkhead, null);
            layout.Refresh();

            // Every room must still reach the exit on foot: bulkhead doors go first, then turnstiles.
            while (ArrangementConnectivity.RoomsThatReach(layout, doors, exit).Count < layout.Rooms.Count)
            {
                if (!Drop(layout, doors, EdgeDoorKind.Bulkhead) && !Drop(layout, doors, EdgeDoorKind.Turnstile))
                {
                    break;
                }
            }
        }

        private static bool Drop(ArrangedLayout layout, RoomDoors doors, EdgeDoorKind kind)
        {
            foreach (RoomId room in doors.Rooms)
            {
                for (int e = 0; e < 6; e++)
                {
                    if (doors[room, e] == kind)
                    {
                        doors[room, e] = EdgeDoorKind.Swing;
                        doors.SetLocked(room, e, false);
                        layout.Refresh();
                        return true;
                    }
                }
            }

            return false;
        }

        private static List<int> Pick(List<int> pool, int floor, IRandom rng, List<int> exclude)
        {
            List<int> valid = exclude == null ? new List<int>(pool) : pool.FindAll(i => !exclude.Contains(i));
            List<int> chosen = new List<int>();
            if (valid.Count == 0)
            {
                return chosen;
            }

            for (int i = valid.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(i + 1);
                (valid[i], valid[j]) = (valid[j], valid[i]);
            }

            int count = floor >= 2 ? Mathf.Min(rng.NextInt(2) + 1, valid.Count) : Mathf.Min(1, valid.Count);
            for (int i = 0; i < count; i++)
            {
                chosen.Add(valid[i]);
            }

            return chosen;
        }

        private static void Assign(ArrangedLayout layout, RoomDoors doors, List<(RoomId A, RoomId B)> edges, List<int> chosen, EdgeDoorKind kind,
            Dictionary<int, (RoomId from, RoomId to)> orientation)
        {
            foreach (int index in chosen)
            {
                (RoomId a, RoomId b) = edges[index];
                RoomId carrier = orientation != null ? orientation[index].from : (layout.Edges(a)[HexCell.Of(a).EdgeToward(HexCell.Of(b))].HostsDoor ? a : b);
                RoomId other = carrier == a ? b : a;
                int edge = HexCell.Of(carrier).EdgeToward(HexCell.Of(other));
                doors[carrier, edge] = kind;
                doors.SetLocked(carrier, edge, kind == EdgeDoorKind.Bulkhead);
            }
        }

        private static Dictionary<RoomId, int> Distances(ArrangedLayout layout, RoomId from)
        {
            Dictionary<RoomId, int> dist = new Dictionary<RoomId, int> { { from, 0 } };
            Queue<RoomId> open = new Queue<RoomId>();
            open.Enqueue(from);
            while (open.Count > 0)
            {
                RoomId room = open.Dequeue();
                foreach (RoomId next in layout.Neighbors(room))
                {
                    if (!dist.ContainsKey(next))
                    {
                        dist[next] = dist[room] + 1;
                        open.Enqueue(next);
                    }
                }
            }

            return dist;
        }
    }
}
