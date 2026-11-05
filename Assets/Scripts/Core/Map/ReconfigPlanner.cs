using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>One room's part in a move: from its cell and turn to another cell and turn (either may be unchanged).</summary>
    public readonly struct RoomMove
    {
        public RoomMove(RoomId room, HexCell from, HexCell to, int fromTurn, int toTurn)
        {
            Room = room;
            From = from;
            To = to;
            FromTurn = ((fromTurn % 6) + 6) % 6;
            ToTurn = ((toTurn % 6) + 6) % 6;
        }

        public RoomId Room { get; }
        public HexCell From { get; }
        public HexCell To { get; }
        public int FromTurn { get; }
        public int ToTurn { get; }

        public RoomMove WithTurn(int toTurn) => new RoomMove(Room, From, To, FromTurn, ((toTurn % 6) + 6) % 6);

        /// <summary>The shortest way round from the old turn to the new one, in 60 degree steps (-2..3; a half turn goes the positive way).</summary>
        public int TurnSteps
        {
            get
            {
                int d = (((ToTurn - FromTurn) % 6) + 9) % 6 - 3;
                return d == -3 ? 3 : d;
            }
        }
    }

    /// <summary>How much one move changes, by floor: a number of rooms turned in place, of rings and of slides into holes. Data: change it here.</summary>
    public readonly struct ReconfigAmount
    {
        public ReconfigAmount(int turns, int rings, int slides)
        {
            Turns = turns;
            Rings = rings;
            Slides = slides;
        }

        public int Turns { get; }
        public int Rings { get; }
        public int Slides { get; }

        public static ReconfigAmount For(int floor)
        {
            if (floor <= 2)
            {
                return new ReconfigAmount(0, 0, 0);
            }

            if (floor == 3)
            {
                return new ReconfigAmount(3, 0, 0);
            }

            return floor <= 5 ? new ReconfigAmount(2, 1, 1) : new ReconfigAmount(2, 2, 3);
        }
    }

    /// <summary>
    /// Which rooms change place in one move (moving rooms, D-080), chosen with the floor's random source. Three kinds of action, each
    /// room in at most one: a room turned in place by one or two steps of 60 degrees; a ring (the six cells round a centre, each room
    /// stepping one cell the same way round; the centre stays and belongs to no other action); a room sliding into an empty cell of the
    /// floor's own grid next to it. (Three rooms turning round each other, or two swapping, cannot pass each other on a flat floor.)
    /// A set of actions is returned only if, rooms moving in straight lines on the spread-apart floor, no two ever touch, no two end on
    /// one cell, the occupied cells stay in one piece, no room slides into the cell the exit gate faces (now or after the move) and the
    /// exit gate ends facing an empty cell.
    /// </summary>
    public static class ReconfigPlanner
    {
        /// <summary>Samples along each move for the no-touching check; odd, so the middle of the way is one of them.</summary>
        public const int Samples = 41;

        /// <summary>Rooms must stay at least this far apart (metres) all the way; the closest approach of a ring is about 0.06 m.</summary>
        public const float MinClearance = 0.02f;

        /// <summary>The middle the floor spreads away from: the mean of the cells the rooms started on.</summary>
        public static (float X, float Z) Middle(FloorArrangement arrangement)
        {
            float x = 0f;
            float z = 0f;
            foreach (HexCell cell in arrangement.InitialCells)
            {
                (float cx, float cz) = HexGeometry.CellCenter(cell);
                x += cx;
                z += cz;
            }

            int n = Math.Max(1, arrangement.InitialCells.Count);
            return (x / n, z / n);
        }

        /// <summary>Where a cell is when the floor is fully spread: its distance from the middle grown by the gap over the room width.</summary>
        public static (float X, float Z) SpreadPlace(HexCell cell, (float X, float Z) middle)
        {
            (float cx, float cz) = HexGeometry.CellCenter(cell);
            float scale = 1f + ReconfigRules.SpreadGap / ReconfigRules.RoomWidth;
            return (middle.X + (cx - middle.X) * scale, middle.Z + (cz - middle.Z) * scale);
        }

        /// <summary>
        /// The room's place on its way, <paramref name="travel01"/> of the way along: a straight line between the two spread places,
        /// turning the short way round. <c>YawDegrees</c> is a Unity Euler yaw (clockwise seen from above; turn +1 is -60), 0 at turn 0.
        /// </summary>
        public static (float X, float Z, float YawDegrees) PoseAt(RoomMove move, float travel01, Func<HexCell, (float X, float Z)> spreadPlace)
        {
            (float fx, float fz) = spreadPlace(move.From);
            (float tx, float tz) = spreadPlace(move.To);
            float t = Math.Max(0f, Math.Min(1f, travel01));
            float steps = move.FromTurn + move.TurnSteps * t;
            return (fx + (tx - fx) * t, fz + (tz - fz) * t, -60f * steps);
        }

        public static IReadOnlyList<RoomMove> Plan(
            FloorArrangement arrangement, RoomId exitRoom, int exitLocalEdge, ISet<RoomId> noTurn, ReconfigAmount amount, IRandom random)
        {
            Planner planner = new Planner(arrangement, exitRoom, exitLocalEdge, noTurn ?? new HashSet<RoomId>(), random);
            return planner.Run(amount);
        }

        /// <summary>
        /// The smallest gap between any two rooms over the whole of <paramref name="moves"/> (others stay where they are), metres;
        /// negative when two overlap. Rooms are regular hexagons of circumradius <see cref="HexGeometry.Radius"/>.
        /// </summary>
        public static float SmallestGap(FloorArrangement arrangement, IReadOnlyList<RoomMove> moves)
        {
            Planner planner = new Planner(arrangement, default, 0, new HashSet<RoomId>(), null);
            return planner.SmallestGap(moves);
        }

        private sealed class Planner
        {
            private readonly FloorArrangement start;
            private readonly RoomId exit;
            private readonly int exitEdge;
            private readonly ISet<RoomId> noTurn;
            private readonly IRandom random;
            private readonly (float X, float Z) middle;
            private readonly bool hasExit;

            public Planner(FloorArrangement start, RoomId exit, int exitEdge, ISet<RoomId> noTurn, IRandom random)
            {
                this.start = start;
                this.exit = exit;
                this.exitEdge = exitEdge;
                this.noTurn = noTurn;
                this.random = random;
                middle = Middle(start);
                hasExit = start.Contains(exit) && exitEdge >= 0;
            }

            public IReadOnlyList<RoomMove> Run(ReconfigAmount amount)
            {
                List<RoomMove> moves = new List<RoomMove>();
                HashSet<RoomId> used = new HashSet<RoomId>();
                for (int i = 0; i < amount.Rings; i++)
                {
                    TryRing(moves, used);
                }

                for (int i = 0; i < amount.Slides; i++)
                {
                    TrySlide(moves, used);
                }

                for (int i = 0; i < amount.Turns; i++)
                {
                    TryTurn(moves, used);
                }

                return moves;
            }

            private void Shuffle<T>(List<T> list)
            {
                for (int i = list.Count - 1; i > 0; i--)
                {
                    int j = random.NextInt(i + 1);
                    (list[i], list[j]) = (list[j], list[i]);
                }
            }

            private void TryRing(List<RoomMove> moves, HashSet<RoomId> used)
            {
                List<HexCell> centres = new List<HexCell>();
                HashSet<HexCell> seen = new HashSet<HexCell>();
                foreach (RoomId room in start.Rooms)
                {
                    HexCell cell = start.CellOf(room);
                    for (int e = -1; e < 6; e++)
                    {
                        HexCell c = e < 0 ? cell : cell.Step(e);
                        if (seen.Add(c))
                        {
                            centres.Add(c);
                        }
                    }
                }

                List<(HexCell Centre, int Direction)> candidates = new List<(HexCell, int)>();
                foreach (HexCell centre in centres)
                {
                    bool whole = true;
                    for (int e = 0; e < 6 && whole; e++)
                    {
                        whole = start.TryRoomAt(centre.Step(e), out RoomId member) && !used.Contains(member);
                    }

                    if (whole && start.TryRoomAt(centre, out RoomId middleRoom) && used.Contains(middleRoom))
                    {
                        whole = false;
                    }

                    if (whole)
                    {
                        candidates.Add((centre, 1));
                        candidates.Add((centre, -1));
                    }
                }

                Shuffle(candidates);
                foreach ((HexCell centre, int direction) in candidates)
                {
                    List<RoomMove> candidate = new List<RoomMove>(moves);
                    List<RoomId> members = new List<RoomId>();
                    for (int e = 0; e < 6; e++)
                    {
                        start.TryRoomAt(centre.Step(e), out RoomId member);
                        members.Add(member);
                        candidate.Add(new RoomMove(member, centre.Step(e), centre.Step(((e + direction) % 6 + 6) % 6),
                            start.TurnOf(member), start.TurnOf(member)));
                    }

                    if (Accept(candidate))
                    {
                        moves.Clear();
                        moves.AddRange(candidate);
                        used.UnionWith(members);
                        if (start.TryRoomAt(centre, out RoomId middleRoom))
                        {
                            used.Add(middleRoom);
                        }

                        return;
                    }
                }
            }

            private void TrySlide(List<RoomMove> moves, HashSet<RoomId> used)
            {
                HashSet<HexCell> taken = new HashSet<HexCell>();
                foreach (RoomMove move in moves)
                {
                    taken.Add(move.To);
                }

                List<(RoomId Room, HexCell Hole)> candidates = new List<(RoomId, HexCell)>();
                foreach (RoomId room in start.Rooms)
                {
                    if (used.Contains(room))
                    {
                        continue;
                    }

                    for (int e = 0; e < 6; e++)
                    {
                        HexCell hole = start.CellOf(room).Step(e);
                        if (start.IsSlot(hole) && !start.TryRoomAt(hole, out _) && !taken.Contains(hole))
                        {
                            candidates.Add((room, hole));
                        }
                    }
                }

                Shuffle(candidates);
                foreach ((RoomId room, HexCell hole) in candidates)
                {
                    List<RoomMove> candidate = new List<RoomMove>(moves)
                    {
                        new RoomMove(room, start.CellOf(room), hole, start.TurnOf(room), start.TurnOf(room))
                    };
                    if (Accept(candidate))
                    {
                        moves.Clear();
                        moves.AddRange(candidate);
                        used.Add(room);
                        return;
                    }
                }
            }

            private void TryTurn(List<RoomMove> moves, HashSet<RoomId> used)
            {
                int[] steps = { 1, -1, 2, -2 };
                List<(RoomId Room, int Steps)> candidates = new List<(RoomId, int)>();
                foreach (RoomId room in start.Rooms)
                {
                    if (used.Contains(room) || noTurn.Contains(room))
                    {
                        continue;
                    }

                    foreach (int step in steps)
                    {
                        candidates.Add((room, step));
                    }
                }

                Shuffle(candidates);
                foreach ((RoomId room, int step) in candidates)
                {
                    HexCell cell = start.CellOf(room);
                    List<RoomMove> candidate = new List<RoomMove>(moves)
                    {
                        new RoomMove(room, cell, cell, start.TurnOf(room), start.TurnOf(room) + step)
                    };
                    if (Validate(candidate))
                    {
                        moves.Clear();
                        moves.AddRange(candidate);
                        used.Add(room);
                        return;
                    }
                }
            }

            /// <summary>
            /// Whether the exit gate can end facing an empty cell: if the exit room is in the candidate with its turn free, it is turned to the
            /// first way (its own first) that makes the whole thing valid. Edits <paramref name="candidate"/>.
            /// </summary>
            private bool Accept(List<RoomMove> candidate)
            {
                int at = hasExit ? candidate.FindIndex(m => m.Room == exit) : -1;
                if (at < 0 || noTurn.Contains(exit))
                {
                    return Validate(candidate);
                }

                RoomMove exitMove = candidate[at];
                for (int k = 0; k < 6; k++)
                {
                    candidate[at] = exitMove.WithTurn(exitMove.FromTurn + k);
                    if (Validate(candidate))
                    {
                        return true;
                    }
                }

                candidate[at] = exitMove;
                return false;
            }

            private bool Validate(IReadOnlyList<RoomMove> moves)
            {
                Dictionary<RoomId, RoomMove> byRoom = new Dictionary<RoomId, RoomMove>();
                foreach (RoomMove move in moves)
                {
                    byRoom[move.Room] = move;
                }

                Dictionary<HexCell, RoomId> finalOccupant = new Dictionary<HexCell, RoomId>();
                foreach (RoomId room in start.Rooms)
                {
                    HexCell cell = byRoom.TryGetValue(room, out RoomMove move) ? move.To : start.CellOf(room);
                    if (!start.IsSlot(cell) || finalOccupant.ContainsKey(cell))
                    {
                        return false;
                    }

                    finalOccupant[cell] = room;
                }

                if (hasExit)
                {
                    HexCell startFace = start.CellOf(exit).Step(start.WorldEdge(exit, exitEdge));
                    HexCell exitCell = byRoom.TryGetValue(exit, out RoomMove exitMove) ? exitMove.To : start.CellOf(exit);
                    int exitTurn = byRoom.TryGetValue(exit, out exitMove) ? exitMove.ToTurn : start.TurnOf(exit);
                    HexCell finalFace = exitCell.Step(((exitEdge + exitTurn) % 6 + 6) % 6);
                    if (finalOccupant.ContainsKey(finalFace))
                    {
                        return false;
                    }

                    foreach (RoomMove move in moves)
                    {
                        // A slide enters a cell that was empty; the gate's cell, before or after, must never fill.
                        if (!start.TryRoomAt(move.To, out _) && (move.To == startFace || move.To == finalFace))
                        {
                            return false;
                        }
                    }
                }

                // The occupied cells stay in one piece.
                HashSet<HexCell> reached = new HashSet<HexCell>();
                Queue<HexCell> queue = new Queue<HexCell>();
                HexCell first = default;
                foreach (HexCell cell in finalOccupant.Keys)
                {
                    first = cell;
                    break;
                }

                reached.Add(first);
                queue.Enqueue(first);
                while (queue.Count > 0)
                {
                    HexCell cell = queue.Dequeue();
                    for (int e = 0; e < 6; e++)
                    {
                        HexCell next = cell.Step(e);
                        if (finalOccupant.ContainsKey(next) && reached.Add(next))
                        {
                            queue.Enqueue(next);
                        }
                    }
                }

                if (reached.Count != finalOccupant.Count)
                {
                    return false;
                }

                return SmallestGap(moves) > MinClearance;
            }

            public float SmallestGap(IReadOnlyList<RoomMove> moves)
            {
                Dictionary<RoomId, RoomMove> byRoom = new Dictionary<RoomId, RoomMove>();
                foreach (RoomMove move in moves)
                {
                    byRoom[move.Room] = move;
                }

                IReadOnlyList<RoomId> rooms = start.Rooms;
                (float X, float Z, float Angle)[] pose = new (float, float, float)[rooms.Count];
                float smallest = float.MaxValue;
                for (int s = 0; s < Samples; s++)
                {
                    float t = s / (float)(Samples - 1);
                    for (int i = 0; i < rooms.Count; i++)
                    {
                        if (byRoom.TryGetValue(rooms[i], out RoomMove move))
                        {
                            (float x, float z, float yaw) = PoseAt(move, t, cell => SpreadPlace(cell, middle));
                            pose[i] = (x, z, -yaw);
                        }
                        else
                        {
                            (float x, float z) = SpreadPlace(start.CellOf(rooms[i]), middle);
                            pose[i] = (x, z, 60f * start.TurnOf(rooms[i]));
                        }
                    }

                    for (int i = 0; i < rooms.Count; i++)
                    {
                        for (int j = i + 1; j < rooms.Count; j++)
                        {
                            if (!byRoom.ContainsKey(rooms[i]) && !byRoom.ContainsKey(rooms[j]))
                            {
                                continue;
                            }

                            float dx = pose[i].X - pose[j].X;
                            float dz = pose[i].Z - pose[j].Z;
                            if (dx * dx + dz * dz > 4f * HexGeometry.Radius * HexGeometry.Radius + 1f)
                            {
                                continue;
                            }

                            smallest = Math.Min(smallest, Gap(pose[i], pose[j]));
                        }
                    }
                }

                return smallest;
            }

            /// <summary>Separation of two regular hexagons (positive: apart by at least that much along some axis; negative: overlapping).</summary>
            private static float Gap((float X, float Z, float Angle) a, (float X, float Z, float Angle) b)
            {
                float best = float.MinValue;
                for (int polygon = 0; polygon < 2; polygon++)
                {
                    float angle = polygon == 0 ? a.Angle : b.Angle;
                    for (int e = 0; e < 3; e++)
                    {
                        float normal = (angle + 60f + 60f * e) * (float)Math.PI / 180f;
                        float nx = (float)Math.Cos(normal);
                        float nz = (float)Math.Sin(normal);
                        (float minA, float maxA) = Project(a, nx, nz);
                        (float minB, float maxB) = Project(b, nx, nz);
                        best = Math.Max(best, Math.Max(minB - maxA, minA - maxB));
                    }
                }

                return best;
            }

            private static (float Min, float Max) Project((float X, float Z, float Angle) hex, float nx, float nz)
            {
                float min = float.MaxValue;
                float max = float.MinValue;
                for (int k = 0; k < 6; k++)
                {
                    float corner = (hex.Angle + 30f + 60f * k) * (float)Math.PI / 180f;
                    float value = (hex.X + HexGeometry.Radius * (float)Math.Cos(corner)) * nx + (hex.Z + HexGeometry.Radius * (float)Math.Sin(corner)) * nz;
                    min = Math.Min(min, value);
                    max = Math.Max(max, value);
                }

                return (min, max);
            }
        }
    }
}
