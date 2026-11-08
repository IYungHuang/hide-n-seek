using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// The room graph as an oni plans through it (D-082, the user's rule 2026-11-08: every oni breaks down a cracked wall). It is the
    /// floor's <see cref="ArrangedLayout"/> with one addition: the room across an unbroken cracked wall counts as a neighbour, because
    /// an oni can bash its way through. Everything else (rooms, which edge a neighbour is across, heading continued through a room)
    /// is the floor's own, so a floor with no cracks answers exactly as the layout does. The view reads the layout and the doors as they
    /// are now: it is kept by <see cref="ArrangedLayout.Version"/> and <see cref="RoomDoors.Version"/>, so the layout object being reused
    /// after a move, or a wall breaking, shows at once. The player's own map (walls, doors, the floor plan) never reads this.
    /// </summary>
    public sealed class OniWayLayout : IMapLayout
    {
        private readonly ArrangedLayout layout;
        private readonly Dictionary<RoomId, RoomId[]> neighbors = new Dictionary<RoomId, RoomId[]>();
        private readonly Dictionary<RoomId, RoomId?[]> byWorldEdge = new Dictionary<RoomId, RoomId?[]>();
        private int layoutVersion = -1;
        private int doorsVersion = -1;

        public OniWayLayout(ArrangedLayout layout)
        {
            this.layout = layout;
        }

        public ArrangedLayout Layout => layout;

        public IReadOnlyList<RoomId> Rooms => layout.Rooms;

        public bool Contains(RoomId room) => layout.Contains(room);

        public IReadOnlyList<RoomId> Neighbors(RoomId room)
        {
            Update();
            return neighbors.TryGetValue(room, out RoomId[] list) ? list : Array.Empty<RoomId>();
        }

        public bool TryGetNeighbor(RoomId room, int edgeIndex, out RoomId neighbor)
        {
            Update();
            neighbor = default;
            if (edgeIndex < 0 || edgeIndex >= 6 || !byWorldEdge.TryGetValue(room, out RoomId?[] row) || !row[edgeIndex].HasValue)
            {
                return false;
            }

            neighbor = row[edgeIndex].Value;
            return true;
        }

        public bool TryContinue(RoomId from, RoomId via, out RoomId next)
        {
            next = default;
            if (!layout.Contains(from) || !layout.Contains(via))
            {
                return false;
            }

            int world = layout.Arrangement.CellOf(from).EdgeToward(layout.Arrangement.CellOf(via));
            if (world < 0)
            {
                return false;
            }

            return TryGetNeighbor(from, world, out RoomId across) && across == via && TryGetNeighbor(via, world, out next);
        }

        private void Update()
        {
            if (layoutVersion == layout.Version && doorsVersion == layout.Doors.Version)
            {
                return;
            }

            layoutVersion = layout.Version;
            doorsVersion = layout.Doors.Version;
            foreach (RoomId room in layout.Rooms)
            {
                RoomId?[] row = new RoomId?[6];
                List<RoomId> list = new List<RoomId>(6);
                IReadOnlyList<ResolvedEdge> edges = layout.Edges(room);
                for (int world = 0; world < 6; world++)
                {
                    ResolvedEdge edge = edges[layout.Arrangement.LocalEdge(room, world)];
                    if (edge.State == EdgeState.Open || DoorFates.IsCrack(layout.Doors, edge))
                    {
                        row[world] = edge.Across.Value;
                        list.Add(edge.Across.Value);
                    }
                }

                byWorldEdge[room] = row;
                neighbors[room] = list.ToArray();
            }
        }
    }
}
