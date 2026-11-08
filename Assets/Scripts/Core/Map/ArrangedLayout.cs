using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>What stands on one edge of a room right now.</summary>
    public enum EdgeState
    {
        /// <summary>No door on either side (or no room across and no door): a wall.</summary>
        Wall,
        /// <summary>A door on at least one side and a room across: the way is open.</summary>
        Open,
        /// <summary>A door on this side and no room across (the outer rim, a hole in the floor, or the exit): no way to a room; through that door is the abyss.</summary>
        FacesNothing
    }

    /// <summary>One of a room's own edges, resolved against the rooms it meets.</summary>
    public readonly struct ResolvedEdge
    {
        public ResolvedEdge(RoomId room, int localEdge, RoomId? across, int acrossLocalEdge, EdgeState state, bool hostsDoor)
        {
            Room = room;
            LocalEdge = localEdge;
            Across = across;
            AcrossLocalEdge = acrossLocalEdge;
            State = state;
            HostsDoor = hostsDoor;
        }

        public RoomId Room { get; }
        public int LocalEdge { get; }

        /// <summary>The room on the other side, if one stands there.</summary>
        public RoomId? Across { get; }

        /// <summary>The other room's own edge that meets this one (-1 without a room across).</summary>
        public int AcrossLocalEdge { get; }

        public EdgeState State { get; }

        /// <summary>This side's door is the one this edge uses. With a door on both sides, a special kind hosts over a swing door, and otherwise the room with the lower id (Q, then R) does.</summary>
        public bool HostsDoor { get; }
    }

    /// <summary>
    /// The room graph of a floor as its rooms stand now: <see cref="FloorArrangement"/> says where each room is and which way it is
    /// turned, <see cref="RoomDoors"/> says where each has doors, and an edge is open when either side has a door. Its edge indices
    /// (<see cref="TryGetNeighbor"/>) are world edges, the order of <see cref="MazeTopology.EdgeOffsets"/>; <see cref="Edges"/> is
    /// indexed by the room's own edge. Call <see cref="Refresh"/> after the arrangement or the doors change.
    /// </summary>
    public sealed class ArrangedLayout : IMapLayout
    {
        private readonly FloorArrangement arrangement;
        private readonly RoomDoors doors;
        private readonly Dictionary<RoomId, ResolvedEdge[]> edges = new Dictionary<RoomId, ResolvedEdge[]>();
        private readonly Dictionary<RoomId, RoomId[]> neighbors = new Dictionary<RoomId, RoomId[]>();
        private readonly Dictionary<RoomId, RoomId[]> neighborByWorldEdge = new Dictionary<RoomId, RoomId[]>();
        private readonly Dictionary<RoomId, bool[]> openByWorldEdge = new Dictionary<RoomId, bool[]>();

        public ArrangedLayout(FloorArrangement arrangement, RoomDoors doors)
        {
            this.arrangement = arrangement;
            this.doors = doors;
            Refresh();
        }

        public FloorArrangement Arrangement => arrangement;

        public RoomDoors Doors => doors;

        public IReadOnlyList<RoomId> Rooms => arrangement.Rooms;

        public bool Contains(RoomId room) => arrangement.Contains(room);

        /// <summary>The room's six edges, indexed by its own edge number.</summary>
        public IReadOnlyList<ResolvedEdge> Edges(RoomId room) => edges[room];

        /// <summary>Counts <see cref="Refresh"/> calls (the layout is reused after a move), for views over it.</summary>
        public int Version { get; private set; }

        public void Refresh()
        {
            Version++;
            foreach (RoomId room in arrangement.Rooms)
            {
                ResolvedEdge[] row = edges.TryGetValue(room, out ResolvedEdge[] existing) ? existing : new ResolvedEdge[6];
                for (int local = 0; local < 6; local++)
                {
                    row[local] = Resolve(room, local);
                }

                edges[room] = row;

                RoomId[] byWorld = new RoomId[6];
                bool[] open = new bool[6];
                List<RoomId> list = new List<RoomId>(6);
                for (int world = 0; world < 6; world++)
                {
                    ResolvedEdge edge = row[arrangement.LocalEdge(room, world)];
                    if (edge.State == EdgeState.Open)
                    {
                        byWorld[world] = edge.Across.Value;
                        open[world] = true;
                        list.Add(edge.Across.Value);
                    }
                }

                neighborByWorldEdge[room] = byWorld;
                openByWorldEdge[room] = open;
                neighbors[room] = list.ToArray();
            }
        }

        private ResolvedEdge Resolve(RoomId room, int local)
        {
            int world = arrangement.WorldEdge(room, local);
            HexCell cell = arrangement.CellOf(room).Step(world);
            EdgeDoorKind mine = doors[room, local];
            if (!arrangement.TryRoomAt(cell, out RoomId across))
            {
                return new ResolvedEdge(room, local, null, -1, mine != EdgeDoorKind.None ? EdgeState.FacesNothing : EdgeState.Wall, mine != EdgeDoorKind.None);
            }

            int acrossLocal = arrangement.LocalEdge(across, (world + 3) % 6);
            EdgeDoorKind theirs = doors[across, acrossLocal];
            if (mine == EdgeDoorKind.Exit || theirs == EdgeDoorKind.Exit)
            {
                // An exit gate never opens onto a room (the planner keeps a room off the cell it faces).
                return new ResolvedEdge(room, local, across, acrossLocal, mine == EdgeDoorKind.Exit ? EdgeState.FacesNothing : EdgeState.Wall, mine == EdgeDoorKind.Exit);
            }

            if (mine == EdgeDoorKind.None && theirs == EdgeDoorKind.None)
            {
                return new ResolvedEdge(room, local, across, acrossLocal, EdgeState.Wall, false);
            }

            bool hosts = mine != EdgeDoorKind.None
                         && (theirs == EdgeDoorKind.None || Rank(mine) > Rank(theirs) || (Rank(mine) == Rank(theirs) && IsLower(room, across)));
            return new ResolvedEdge(room, local, across, acrossLocal, EdgeState.Open, hosts);
        }

        /// <summary>A special door (turnstile, roll-up grate, bulkhead) outranks a swing door, so a swing door never hides one; the hole a fallen turnstile leaves ranks below it, so a real door across is the one used.</summary>
        private static int Rank(EdgeDoorKind kind) => kind == EdgeDoorKind.Hole ? 0 : kind == EdgeDoorKind.Swing ? 1 : 2;

        /// <summary>Which of two rooms comes first in the hosting order: Q, then R (the order of <see cref="MazeEdge"/>).</summary>
        public static bool IsLower(RoomId a, RoomId b) => a.Q < b.Q || (a.Q == b.Q && a.R < b.R);

        /// <summary>Rooms reachable through an open edge, in world edge order.</summary>
        public IReadOnlyList<RoomId> Neighbors(RoomId room) =>
            neighbors.TryGetValue(room, out RoomId[] list) ? list : Array.Empty<RoomId>();

        /// <summary>The room across world edge <paramref name="edgeIndex"/> when the way is open.</summary>
        public bool TryGetNeighbor(RoomId room, int edgeIndex, out RoomId neighbor)
        {
            neighbor = default;
            if (edgeIndex < 0 || edgeIndex >= 6 || !openByWorldEdge.TryGetValue(room, out bool[] open) || !open[edgeIndex])
            {
                return false;
            }

            neighbor = neighborByWorldEdge[room][edgeIndex];
            return true;
        }

        public bool TryContinue(RoomId from, RoomId via, out RoomId next)
        {
            next = default;
            if (!arrangement.Contains(from) || !arrangement.Contains(via))
            {
                return false;
            }

            int world = arrangement.CellOf(from).EdgeToward(arrangement.CellOf(via));
            if (world < 0)
            {
                return false;
            }

            return TryGetNeighbor(from, world, out RoomId across) && across == via && TryGetNeighbor(via, world, out next);
        }
    }
}
