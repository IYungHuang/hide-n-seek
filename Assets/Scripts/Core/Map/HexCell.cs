using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// A place on the floor's hex grid (axial coordinates), as opposed to <see cref="RoomId"/>, which says which room it is.
    /// A room starts on the cell equal to its id; moving rooms (D-080) put rooms on other cells.
    /// </summary>
    public readonly struct HexCell : IEquatable<HexCell>
    {
        public readonly int Q;
        public readonly int R;

        public HexCell(int q, int r)
        {
            Q = q;
            R = r;
        }

        /// <summary>The cell a room is built on: the room's id read as a coordinate.</summary>
        public static HexCell Of(RoomId room) => new HexCell(room.Q, room.R);

        /// <summary>The cell across world edge <paramref name="worldEdge"/> (0..5, the order of <see cref="MazeTopology.EdgeOffsets"/>).</summary>
        public HexCell Step(int worldEdge)
        {
            (int dq, int dr) = MazeTopology.EdgeOffsets[((worldEdge % 6) + 6) % 6];
            return new HexCell(Q + dq, R + dr);
        }

        /// <summary>The world edge of this cell that faces <paramref name="other"/>, or -1 when the cells do not touch.</summary>
        public int EdgeToward(HexCell other)
        {
            for (int edge = 0; edge < 6; edge++)
            {
                if (Step(edge).Equals(other))
                {
                    return edge;
                }
            }

            return -1;
        }

        public bool Equals(HexCell other) => Q == other.Q && R == other.R;

        public override bool Equals(object obj) => obj is HexCell other && Equals(other);

        public override int GetHashCode() => unchecked(Q * 397 ^ R);

        public static bool operator ==(HexCell a, HexCell b) => a.Equals(b);

        public static bool operator !=(HexCell a, HexCell b) => !a.Equals(b);

        public override string ToString() => "[" + Q + "," + R + "]";
    }
}
