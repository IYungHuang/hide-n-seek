using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>Room graph. Rules (oni AI, pressure, prediction) depend on this, never on scene objects.</summary>
    public interface IMapLayout
    {
        IReadOnlyList<RoomId> Rooms { get; }

        bool Contains(RoomId room);

        /// <summary>Rooms directly reachable from <paramref name="room"/>.</summary>
        IReadOnlyList<RoomId> Neighbors(RoomId room);

        /// <summary>The room across the given edge index (0..5), if reachable.</summary>
        bool TryGetNeighbor(RoomId room, int edgeIndex, out RoomId neighbor);

        /// <summary>
        /// The room reached by keeping the same heading when going <paramref name="from"/> to <paramref name="via"/>.
        /// False when the layout has no room in that direction.
        /// </summary>
        bool TryContinue(RoomId from, RoomId via, out RoomId next);
    }
}
