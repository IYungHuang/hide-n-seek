using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>What a move did to the special doors: the turnstiles that fell and the doors that jammed open for good.</summary>
    public sealed class DoorFateResult
    {
        /// <summary>Turnstiles that are a <see cref="EdgeDoorKind.Hole"/> now, as the room that carries the door and its own edge.</summary>
        public List<(RoomId Room, int LocalEdge)> Fallen { get; } = new List<(RoomId, int)>();

        /// <summary>Roll-up grates and bulkhead doors that are stuck open for good.</summary>
        public List<(RoomId Room, int LocalEdge)> Jammed { get; } = new List<(RoomId, int)>();

        /// <summary>How many of <see cref="Jammed"/> were broken only because the oni had no way (not by the roll).</summary>
        public int JammedForTheOni { get; set; }

        /// <summary>How many of <see cref="Fallen"/> fell only because the oni had no way and no cycled door could be broken instead.</summary>
        public int FallenForTheOni { get; set; }
    }

    /// <summary>
    /// What happens to the special doors when rooms move (D-081), as pure rules. A turnstile on a room that changed place falls and
    /// leaves a <see cref="EdgeDoorKind.Hole"/>; every roll-up grate and bulkhead door the alarm opened rolls once for being broken
    /// (<see cref="JamChance"/>) and a broken one is stuck open for good (<see cref="RoomDoors.StuckOpen"/>). The oni must never be
    /// penned in by doors it cannot pass: when the rolls leave it without a way, a door that was cycled is broken as well, else a
    /// turnstile falls. A floor that never moves has no fates; only the start-of-floor backstops apply there.
    /// </summary>
    public static class DoorFates
    {
        /// <summary>The chance that a door the alarm opened does not close again and stays open.</summary>
        public const float JamChance = 0.5f;

        private const ulong DoorSalt = 1UL << 40;

        /// <summary>Whether an oni can walk through <paramref name="edge"/> (an edge of the room it stands in): the way is open and the door the edge uses is a swing door, a hole, or a grate or bulkhead door that is stuck open.</summary>
        public static bool CanOniWalk(RoomDoors doors, ResolvedEdge edge)
        {
            if (IsCrack(doors, edge))
            {
                // An unbroken cracked wall with a room across: the oni breaks it down (D-082, the user's rule 2026-11-08), so it is a way.
                return true;
            }

            if (edge.State != EdgeState.Open)
            {
                return false;
            }

            RoomId host = edge.HostsDoor ? edge.Room : edge.Across.Value;
            int hostEdge = edge.HostsDoor ? edge.LocalEdge : edge.AcrossLocalEdge;
            switch (doors[host, hostEdge])
            {
                case EdgeDoorKind.Swing:
                case EdgeDoorKind.Hole:
                    return true;
                case EdgeDoorKind.Rollup:
                case EdgeDoorKind.Bulkhead:
                    return doors.StuckOpen(host, hostEdge);
                default:
                    return false;
            }
        }

        /// <summary>Whether <paramref name="edge"/> is a wall with a crack on either of its two sides and a room across: something an oni can break through.</summary>
        public static bool IsCrack(RoomDoors doors, ResolvedEdge edge) =>
            edge.State == EdgeState.Wall && edge.Across.HasValue
            && (doors.Cracked(edge.Room, edge.LocalEdge) || doors.Cracked(edge.Across.Value, edge.AcrossLocalEdge));

        /// <summary>Whether the rooms are one piece for an oni: every room can be reached from every other through <see cref="CanOniWalk"/> edges.</summary>
        public static bool OnisCanReachEverywhere(ArrangedLayout layout, RoomDoors doors)
        {
            Components(layout, doors, out int count);
            return count <= 1;
        }

        /// <summary>
        /// The turnstiles that fall when <paramref name="moves"/> are made: those a moved room carries and its edge uses, once the rooms
        /// stand where the moves put them. Repairs only add doors that rank lower, so the list does not change afterwards. In
        /// (room, edge) order.
        /// </summary>
        public static IReadOnlyList<(RoomId Room, int LocalEdge)> TurnstilesThatWillFall(FloorArrangement arrangement, RoomDoors doors, IReadOnlyList<RoomMove> moves)
        {
            FloorArrangement after = arrangement.Clone();
            List<(RoomId Room, HexCell Cell, int Turn)> placements = new List<(RoomId, HexCell, int)>();
            HashSet<RoomId> moved = new HashSet<RoomId>();
            foreach (RoomMove move in moves)
            {
                if (move.From == move.To && move.FromTurn == move.ToTurn)
                {
                    continue;
                }

                placements.Add((move.Room, move.To, move.ToTurn));
                moved.Add(move.Room);
            }

            after.PlaceAll(placements);
            ArrangedLayout layout = new ArrangedLayout(after, doors);
            List<(RoomId Room, int LocalEdge)> falling = new List<(RoomId, int)>();
            foreach (RoomId room in moved)
            {
                IReadOnlyList<ResolvedEdge> edges = layout.Edges(room);
                for (int local = 0; local < 6; local++)
                {
                    if (edges[local].HostsDoor && doors[room, local] == EdgeDoorKind.Turnstile)
                    {
                        falling.Add((room, local));
                    }
                }
            }

            falling.Sort(CompareDoors);
            return falling;
        }

        /// <summary>
        /// The fates after a move, written into <paramref name="doors"/> (and <paramref name="layout"/> refreshed): the falling turnstiles
        /// become holes; each door in <paramref name="cycled"/> (the grates and bulkhead doors the alarm opened) rolls alone, its seed
        /// from the floor seed, the move and the door itself, so another door being left out changes nothing for it; then, while an
        /// oni cannot reach every room, a cycled door that joins two pieces is broken (the choice is the move's), else a turnstile that
        /// joins two pieces falls. It stops without a way when there is no such door.
        /// </summary>
        public static DoorFateResult AfterMove(ArrangedLayout layout, RoomDoors doors, IReadOnlyList<(RoomId Room, int LocalEdge)> falling,
            IReadOnlyList<(RoomId Room, int LocalEdge)> cycled, ulong floorSeed, int moveIndex)
        {
            DoorFateResult result = new DoorFateResult();
            foreach ((RoomId room, int edge) in falling)
            {
                if (doors[room, edge] == EdgeDoorKind.Turnstile || doors[room, edge] == EdgeDoorKind.Hole)
                {
                    doors[room, edge] = EdgeDoorKind.Hole;
                    result.Fallen.Add((room, edge));
                }
            }

            foreach ((RoomId room, int edge) in cycled)
            {
                if (!IsGrateOrBulkhead(doors[room, edge]) || doors.StuckOpen(room, edge))
                {
                    continue;
                }

                if (SeededRandom.Derive(floorSeed, DoorSalt ^ HashOf(moveIndex, room, edge)).NextFloat() < JamChance)
                {
                    Jam(doors, room, edge);
                    result.Jammed.Add((room, edge));
                }
            }

            layout.Refresh();
            Backstop(layout, doors, cycled, SeededRandom.Derive(floorSeed, (ulong)moveIndex), result);
            result.Fallen.Sort(CompareDoors);
            result.Jammed.Sort(CompareDoors);
            return result;
        }

        /// <summary>
        /// What a floor needs when it begins so that an oni is not penned in: if its rooms are not one piece for an oni, a grate or
        /// bulkhead door that joins two pieces is stuck open from the start, else a turnstile that joins two pieces lies fallen.
        /// Nothing changes when the oni already has its way.
        /// </summary>
        public static DoorFateResult AtFloorStart(ArrangedLayout layout, RoomDoors doors, ulong floorSeed)
        {
            DoorFateResult result = new DoorFateResult();
            layout.Refresh();
            Backstop(layout, doors, null, SeededRandom.Derive(floorSeed, 0xF100A5UL), result);
            result.Fallen.Sort(CompareDoors);
            result.Jammed.Sort(CompareDoors);
            return result;
        }

        /// <summary>
        /// A floor that stays still has no move to break doors: where a grate, bulkhead door or turnstile leaves an oni cut off, it is
        /// an ordinary swing door instead (the user's pick, 2026-11-06). Of the doors that join two pieces one is chosen (in (room,
        /// edge) order, by the floor's random source) and changed, until the rooms are one piece or none is left. Returns the doors
        /// it changed.
        /// </summary>
        public static IReadOnlyList<(RoomId Room, int LocalEdge)> OpenWaysOnAStillFloor(ArrangedLayout layout, RoomDoors doors, ulong floorSeed)
        {
            List<(RoomId Room, int LocalEdge)> changed = new List<(RoomId, int)>();
            IRandom random = SeededRandom.Derive(floorSeed, 0x57111UL);
            layout.Refresh();
            for (int guard = 0; guard < layout.Rooms.Count * 6; guard++)
            {
                Dictionary<RoomId, int> component = Components(layout, doors, out int count);
                if (count <= 1)
                {
                    break;
                }

                List<(RoomId Room, int LocalEdge)> candidates = DoorsBetweenPieces(layout, doors, component,
                    kind => kind == EdgeDoorKind.Turnstile || IsGrateOrBulkhead(kind));
                if (candidates.Count == 0)
                {
                    break;
                }

                candidates.Sort(CompareDoors);
                (RoomId room, int edge) = candidates[random.NextInt(candidates.Count)];
                doors[room, edge] = EdgeDoorKind.Swing;
                doors.SetLocked(room, edge, false);
                doors.SetStuckOpen(room, edge, false);
                layout.Refresh();
                changed.Add((room, edge));
            }

            return changed;
        }

        private static void Backstop(ArrangedLayout layout, RoomDoors doors, IReadOnlyList<(RoomId Room, int LocalEdge)> cycled, IRandom random, DoorFateResult result)
        {
            for (int guard = 0; guard < layout.Rooms.Count * 6; guard++)
            {
                Dictionary<RoomId, int> component = Components(layout, doors, out int count);
                if (count <= 1)
                {
                    break;
                }

                // A grate or bulkhead door (the ones that cycled, after a move; any, at the start of a floor) joins two pieces: break it.
                List<(RoomId Room, int LocalEdge)> jammable = DoorsBetweenPieces(layout, doors, component,
                    kind => IsGrateOrBulkhead(kind));
                jammable.RemoveAll(door => doors.StuckOpen(door.Room, door.LocalEdge) || (cycled != null && !Contains(cycled, door)));
                if (jammable.Count > 0)
                {
                    jammable.Sort(CompareDoors);
                    (RoomId room, int edge) = jammable[random.NextInt(jammable.Count)];
                    Jam(doors, room, edge);
                    layout.Refresh();
                    result.Jammed.Add((room, edge));
                    result.JammedForTheOni++;
                    continue;
                }

                List<(RoomId Room, int LocalEdge)> turnstiles = DoorsBetweenPieces(layout, doors, component, kind => kind == EdgeDoorKind.Turnstile);
                if (turnstiles.Count == 0)
                {
                    break;
                }

                turnstiles.Sort(CompareDoors);
                (RoomId fallenRoom, int fallenEdge) = turnstiles[random.NextInt(turnstiles.Count)];
                doors[fallenRoom, fallenEdge] = EdgeDoorKind.Hole;
                layout.Refresh();
                result.Fallen.Add((fallenRoom, fallenEdge));
                result.FallenForTheOni++;
            }
        }

        private static void Jam(RoomDoors doors, RoomId room, int edge)
        {
            doors.SetStuckOpen(room, edge, true);
            doors.SetLocked(room, edge, false);
        }

        private static bool IsGrateOrBulkhead(EdgeDoorKind kind) => kind == EdgeDoorKind.Rollup || kind == EdgeDoorKind.Bulkhead;

        private static bool Contains(IReadOnlyList<(RoomId Room, int LocalEdge)> list, (RoomId Room, int LocalEdge) door)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Room == door.Room && list[i].LocalEdge == door.LocalEdge)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The doors the edges use (the carrying room and its own edge) that open onto a room of another piece and are of a wanted kind.</summary>
        private static List<(RoomId Room, int LocalEdge)> DoorsBetweenPieces(ArrangedLayout layout, RoomDoors doors, Dictionary<RoomId, int> component, System.Predicate<EdgeDoorKind> wanted)
        {
            List<(RoomId Room, int LocalEdge)> found = new List<(RoomId, int)>();
            foreach (RoomId room in layout.Rooms)
            {
                IReadOnlyList<ResolvedEdge> edges = layout.Edges(room);
                for (int local = 0; local < 6; local++)
                {
                    ResolvedEdge edge = edges[local];
                    if (edge.State == EdgeState.Open && edge.HostsDoor && component[room] != component[edge.Across.Value] && wanted(doors[room, local]))
                    {
                        found.Add((room, local));
                    }
                }
            }

            return found;
        }

        /// <summary>The pieces the rooms fall into for an oni: a piece number per room, and how many pieces there are.</summary>
        private static Dictionary<RoomId, int> Components(ArrangedLayout layout, RoomDoors doors, out int count)
        {
            Dictionary<RoomId, int> component = new Dictionary<RoomId, int>();
            count = 0;
            Stack<RoomId> open = new Stack<RoomId>();
            foreach (RoomId start in layout.Rooms)
            {
                if (component.ContainsKey(start))
                {
                    continue;
                }

                component[start] = count;
                open.Push(start);
                while (open.Count > 0)
                {
                    RoomId room = open.Pop();
                    IReadOnlyList<ResolvedEdge> edges = layout.Edges(room);
                    for (int local = 0; local < 6; local++)
                    {
                        if (CanOniWalk(doors, edges[local]) && !component.ContainsKey(edges[local].Across.Value))
                        {
                            component[edges[local].Across.Value] = count;
                            open.Push(edges[local].Across.Value);
                        }
                    }
                }

                count++;
            }

            return component;
        }

        private static int CompareDoors((RoomId Room, int LocalEdge) a, (RoomId Room, int LocalEdge) b)
        {
            if (a.Room.Q != b.Room.Q)
            {
                return a.Room.Q.CompareTo(b.Room.Q);
            }

            if (a.Room.R != b.Room.R)
            {
                return a.Room.R.CompareTo(b.Room.R);
            }

            return a.LocalEdge.CompareTo(b.LocalEdge);
        }

        private static ulong HashOf(int moveIndex, RoomId room, int edge)
        {
            unchecked
            {
                ulong h = (ulong)(moveIndex + 1);
                h = h * 1000003UL + (ulong)(room.Q + 1024);
                h = h * 1000003UL + (ulong)(room.R + 1024);
                h = h * 1000003UL + (ulong)edge;
                return h;
            }
        }
    }
}
