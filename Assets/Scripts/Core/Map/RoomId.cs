using System;

namespace HideNSeek.Core
{
    /// <summary>Stable room identity: axial hex coordinate. Safe to serialize and send over the network.</summary>
    public readonly struct RoomId : IEquatable<RoomId>
    {
        public readonly int Q;
        public readonly int R;

        public RoomId(int q, int r)
        {
            Q = q;
            R = r;
        }

        public bool Equals(RoomId other) => Q == other.Q && R == other.R;

        public override bool Equals(object obj) => obj is RoomId other && Equals(other);

        public override int GetHashCode() => unchecked(Q * 397 ^ R);

        public static bool operator ==(RoomId a, RoomId b) => a.Equals(b);

        public static bool operator !=(RoomId a, RoomId b) => !a.Equals(b);

        public override string ToString() => "(" + Q + "," + R + ")";
    }
}
