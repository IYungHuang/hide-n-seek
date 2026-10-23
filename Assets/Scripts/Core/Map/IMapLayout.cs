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
    }
}
