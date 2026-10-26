using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// Type of connection between adjacent rooms along a shared hex edge.
    /// </summary>
    public enum MazeEdgeKind
    {
        SolidWall = 0,
        OpenDoor = 1
    }

    /// <summary>
    /// Represents an unordered edge between two adjacent rooms in axial honeycomb coordinates.
    /// </summary>
    public struct MazeEdge : IEquatable<MazeEdge>
    {
        public RoomId RoomA { get; }
        public RoomId RoomB { get; }

        public MazeEdge(RoomId a, RoomId b)
        {
            if (a.Q < b.Q || (a.Q == b.Q && a.R < b.R))
            {
                RoomA = a;
                RoomB = b;
            }
            else
            {
                RoomA = b;
                RoomB = a;
            }
        }

        public bool Equals(MazeEdge other) => RoomA == other.RoomA && RoomB == other.RoomB;
        public override bool Equals(object obj) => obj is MazeEdge other && Equals(other);
        public override int GetHashCode() => unchecked((RoomA.GetHashCode() * 397) ^ RoomB.GetHashCode());
        public override string ToString() => $"Edge({RoomA} <-> {RoomB})";
    }
}
