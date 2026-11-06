using System.Collections.Generic;

namespace HideNSeek.Core
{
    public enum EdgeDoorKind
    {
        None,
        Swing,
        Turnstile,
        Rollup,
        Bulkhead,
        Exit,
        /// <summary>
        /// What a turnstile that fell leaves: an empty doorway, walked both ways by people and onis. It ranks below a swing door, so
        /// a swing door on the other side is the door the edge uses; facing nothing it is a hole in the floor's rim.
        /// </summary>
        Hole
    }

    /// <summary>
    /// Which of its six edges each room has a door on, and of what kind (moving rooms: a door belongs to its room and turns with
    /// it, so the edges are the room's own, "local" ones). Whether a door is used is decided by <see cref="ArrangedLayout"/>:
    /// an edge opens when either side has a door.
    /// </summary>
    public sealed class RoomDoors
    {
        private readonly List<RoomId> rooms;
        private readonly Dictionary<RoomId, EdgeDoorKind[]> kinds = new Dictionary<RoomId, EdgeDoorKind[]>();
        private readonly HashSet<(RoomId Room, int Edge)> locked = new HashSet<(RoomId, int)>();
        private readonly HashSet<(RoomId Room, int Edge)> stuckOpen = new HashSet<(RoomId, int)>();

        public RoomDoors(IEnumerable<RoomId> roomIds)
        {
            rooms = new List<RoomId>(roomIds);
            foreach (RoomId room in rooms)
            {
                kinds[room] = new EdgeDoorKind[6];
            }
        }

        /// <summary>The rooms, in the order they were given.</summary>
        public IReadOnlyList<RoomId> Rooms => rooms;

        public EdgeDoorKind this[RoomId room, int localEdge]
        {
            get => kinds.TryGetValue(room, out EdgeDoorKind[] row) && localEdge >= 0 && localEdge < 6 ? row[localEdge] : EdgeDoorKind.None;
            set => kinds[room][localEdge] = value;
        }

        /// <summary>A bulkhead door that has not been opened yet: it does not count as a way through.</summary>
        public bool Locked(RoomId room, int localEdge) => locked.Contains((room, localEdge));

        public void SetLocked(RoomId room, int localEdge, bool value)
        {
            if (value)
            {
                locked.Add((room, localEdge));
            }
            else
            {
                locked.Remove((room, localEdge));
            }
        }

        /// <summary>A roll-up grate or bulkhead door that jammed open for good (a move broke it): a way through for everyone, whatever its lock.</summary>
        public bool StuckOpen(RoomId room, int localEdge) => stuckOpen.Contains((room, localEdge));

        public void SetStuckOpen(RoomId room, int localEdge, bool value)
        {
            if (value)
            {
                stuckOpen.Add((room, localEdge));
            }
            else
            {
                stuckOpen.Remove((room, localEdge));
            }
        }

        /// <summary>Makes this the same as <paramref name="other"/> (same rooms): a floor put back as it started.</summary>
        public void CopyFrom(RoomDoors other)
        {
            foreach (RoomId room in rooms)
            {
                other.kinds[room].CopyTo(kinds[room], 0);
            }

            locked.Clear();
            foreach ((RoomId room, int edge) in other.locked)
            {
                locked.Add((room, edge));
            }

            stuckOpen.Clear();
            foreach ((RoomId room, int edge) in other.stuckOpen)
            {
                stuckOpen.Add((room, edge));
            }
        }

        public RoomDoors Clone()
        {
            RoomDoors copy = new RoomDoors(rooms);
            foreach (RoomId room in rooms)
            {
                kinds[room].CopyTo(copy.kinds[room], 0);
            }

            foreach ((RoomId room, int edge) in locked)
            {
                copy.locked.Add((room, edge));
            }

            foreach ((RoomId room, int edge) in stuckOpen)
            {
                copy.stuckOpen.Add((room, edge));
            }

            return copy;
        }
    }
}
