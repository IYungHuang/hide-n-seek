using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>Parallelogram of regular hexagons in axial coordinates; each room has up to 6 neighbors.</summary>
    public sealed class HoneycombLayout : IMapLayout
    {
        public const int EdgeCount = 6;

        // Edge order: 30-90, 90-150, 150-210, 210-270, 270-330, 330-30 degrees.
        // Geometry code indexes walls by this order, so do not reorder.
        private static readonly (int dq, int dr)[] EdgeOffsets =
        {
            (0, 1),
            (-1, 1),
            (-1, 0),
            (0, -1),
            (1, -1),
            (1, 0)
        };

        private readonly Dictionary<RoomId, IReadOnlyList<RoomId>> neighbors =
            new Dictionary<RoomId, IReadOnlyList<RoomId>>();

        private readonly List<RoomId> rooms = new List<RoomId>();

        public int Width { get; }
        public int Height { get; }

        public IReadOnlyList<RoomId> Rooms => rooms;

        public HoneycombLayout(int width, int height)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

            Width = width;
            Height = height;

            for (int r = 0; r < height; r++)
            {
                for (int q = 0; q < width; q++)
                {
                    rooms.Add(new RoomId(q, r));
                }
            }

            foreach (RoomId room in rooms)
            {
                List<RoomId> list = new List<RoomId>(EdgeCount);
                for (int edge = 0; edge < EdgeCount; edge++)
                {
                    if (TryGetNeighbor(room, edge, out RoomId neighbor))
                    {
                        list.Add(neighbor);
                    }
                }

                neighbors.Add(room, list);
            }
        }

        public bool Contains(RoomId room) =>
            room.Q >= 0 && room.Q < Width && room.R >= 0 && room.R < Height;

        public IReadOnlyList<RoomId> Neighbors(RoomId room)
        {
            return neighbors.TryGetValue(room, out IReadOnlyList<RoomId> list)
                ? list
                : Array.Empty<RoomId>();
        }

        public bool TryContinue(RoomId from, RoomId via, out RoomId next)
        {
            for (int edge = 0; edge < EdgeCount; edge++)
            {
                (int dq, int dr) = EdgeOffsets[edge];
                if (from.Q + dq == via.Q && from.R + dr == via.R)
                {
                    next = new RoomId(via.Q + dq, via.R + dr);
                    return Contains(from) && Contains(via) && Contains(next);
                }
            }

            next = default;
            return false;
        }

        /// <summary>Neighbor across hex edge <paramref name="edgeIndex"/> (0-5); false on the map boundary.</summary>
        public bool TryGetNeighbor(RoomId room, int edgeIndex, out RoomId neighbor)
        {
            if (edgeIndex < 0 || edgeIndex >= EdgeCount)
            {
                throw new ArgumentOutOfRangeException(nameof(edgeIndex));
            }

            (int dq, int dr) = EdgeOffsets[edgeIndex];
            neighbor = new RoomId(room.Q + dq, room.R + dr);
            return Contains(room) && Contains(neighbor);
        }
    }
}
