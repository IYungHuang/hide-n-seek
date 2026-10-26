using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// Procedural topology of a hexagonal honeycomb maze.
    /// Implements <see cref="IMapLayout"/> such that navigation and pathing only traverse through open doors.
    /// </summary>
    public sealed class MazeTopology : IMapLayout
    {
        public const int EdgeCount = 6;

        public static readonly (int Q, int R)[] EdgeOffsets =
        {
            (0, 1),
            (-1, 1),
            (-1, 0),
            (0, -1),
            (1, -1),
            (1, 0)
        };

        private readonly HashSet<RoomId> activeRooms;
        private readonly List<RoomId> roomList;
        private readonly Dictionary<MazeEdge, MazeEdgeKind> edgeMap;
        private readonly Dictionary<RoomId, List<RoomId>> passableNeighbors;
        private readonly Dictionary<RoomId, List<RoomId>> geometricNeighbors;

        public int Width { get; }
        public int Height { get; }
        public RoomId SpawnCoord { get; }
        public RoomId ExitCoord { get; }

        public IReadOnlyList<RoomId> Rooms => roomList;
        public IReadOnlyDictionary<MazeEdge, MazeEdgeKind> Edges => edgeMap;

        public MazeTopology(
            int width,
            int height,
            IEnumerable<RoomId> rooms,
            IDictionary<MazeEdge, MazeEdgeKind> edges,
            RoomId spawnCoord,
            RoomId exitCoord)
        {
            Width = width;
            Height = height;
            activeRooms = new HashSet<RoomId>(rooms);
            roomList = new List<RoomId>(activeRooms);
            edgeMap = new Dictionary<MazeEdge, MazeEdgeKind>(edges);
            SpawnCoord = spawnCoord;
            ExitCoord = exitCoord;

            passableNeighbors = new Dictionary<RoomId, List<RoomId>>();
            geometricNeighbors = new Dictionary<RoomId, List<RoomId>>();

            foreach (RoomId room in roomList)
            {
                passableNeighbors[room] = new List<RoomId>(EdgeCount);
                geometricNeighbors[room] = new List<RoomId>(EdgeCount);

                for (int edge = 0; edge < EdgeCount; edge++)
                {
                    (int dq, int dr) = EdgeOffsets[edge];
                    RoomId neighbor = new RoomId(room.Q + dq, room.R + dr);
                    if (activeRooms.Contains(neighbor))
                    {
                        geometricNeighbors[room].Add(neighbor);
                        MazeEdge me = new MazeEdge(room, neighbor);
                        if (edgeMap.TryGetValue(me, out MazeEdgeKind kind) && kind == MazeEdgeKind.OpenDoor)
                        {
                            passableNeighbors[room].Add(neighbor);
                        }
                    }
                }
            }
        }

        public bool Contains(RoomId room) => activeRooms.Contains(room);

        /// <summary>
        /// Returns only rooms directly reachable through an open door.
        /// Rooms blocked by a solid wall are not returned.
        /// </summary>
        public IReadOnlyList<RoomId> Neighbors(RoomId room)
        {
            return passableNeighbors.TryGetValue(room, out List<RoomId> list)
                ? list
                : Array.Empty<RoomId>();
        }

        /// <summary>
        /// Returns all geometrically adjacent rooms regardless of whether a wall or door separates them.
        /// </summary>
        public IReadOnlyList<RoomId> AllGeometricNeighbors(RoomId room)
        {
            return geometricNeighbors.TryGetValue(room, out List<RoomId> list)
                ? list
                : Array.Empty<RoomId>();
        }

        public bool HasDoor(RoomId a, RoomId b)
        {
            MazeEdge me = new MazeEdge(a, b);
            return edgeMap.TryGetValue(me, out MazeEdgeKind kind) && kind == MazeEdgeKind.OpenDoor;
        }

        public bool HasDoor(RoomId room, int edgeIndex)
        {
            if (edgeIndex < 0 || edgeIndex >= EdgeCount) return false;
            (int dq, int dr) = EdgeOffsets[edgeIndex];
            RoomId neighbor = new RoomId(room.Q + dq, room.R + dr);
            return HasDoor(room, neighbor);
        }

        public bool TryGetNeighbor(RoomId room, int edgeIndex, out RoomId neighbor)
        {
            neighbor = default;
            if (edgeIndex < 0 || edgeIndex >= EdgeCount) return false;
            if (!activeRooms.Contains(room)) return false;

            (int dq, int dr) = EdgeOffsets[edgeIndex];
            RoomId candidate = new RoomId(room.Q + dq, room.R + dr);
            if (!activeRooms.Contains(candidate)) return false;

            if (!HasDoor(room, candidate)) return false;

            neighbor = candidate;
            return true;
        }

        public MazeEdgeKind GetEdgeKind(RoomId a, RoomId b)
        {
            MazeEdge me = new MazeEdge(a, b);
            return edgeMap.TryGetValue(me, out MazeEdgeKind kind) ? kind : MazeEdgeKind.SolidWall;
        }

        public MazeEdgeKind GetEdgeKind(RoomId room, int edgeIndex)
        {
            if (edgeIndex < 0 || edgeIndex >= EdgeCount) return MazeEdgeKind.SolidWall;
            (int dq, int dr) = EdgeOffsets[edgeIndex];
            RoomId neighbor = new RoomId(room.Q + dq, room.R + dr);
            return GetEdgeKind(room, neighbor);
        }

        public bool TryContinue(RoomId from, RoomId via, out RoomId next)
        {
            for (int edge = 0; edge < EdgeCount; edge++)
            {
                (int dq, int dr) = EdgeOffsets[edge];
                if (from.Q + dq == via.Q && from.R + dr == via.R)
                {
                    next = new RoomId(via.Q + dq, via.R + dr);
                    return Contains(from) && Contains(via) && Contains(next) &&
                           HasDoor(from, via) && HasDoor(via, next);
                }
            }

            next = default;
            return false;
        }
    }
}
