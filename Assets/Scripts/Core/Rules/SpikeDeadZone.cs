using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// A patch of a room's floor where the spikes do not rise (D-082): a strip in front of a cracked wall, so a body kicking at it is not
    /// standing on spikes. Stated in the room's own frame (x, z from its middle), so it turns with the room. It starts at the wall's
    /// middle point and runs <c>depth</c> into the room along (<c>dirX</c>, <c>dirZ</c>), <c>width</c> across, centred on the wall's point;
    /// behind the wall is not in it. The stay clock and what the overstay noise does are not touched by it: only the spikes' floor is.
    /// </summary>
    public readonly struct SpikeDeadZone : IEquatable<SpikeDeadZone>
    {
        public SpikeDeadZone(float x, float z, float dirX, float dirZ, float depth, float width)
        {
            float length = (float)Math.Sqrt(dirX * dirX + dirZ * dirZ);
            X = x;
            Z = z;
            DirX = length > 1e-6f ? dirX / length : 0f;
            DirZ = length > 1e-6f ? dirZ / length : 0f;
            Depth = depth;
            Width = width;
        }

        public float X { get; }
        public float Z { get; }

        /// <summary>The way into the room, a unit vector.</summary>
        public float DirX { get; }
        public float DirZ { get; }
        public float Depth { get; }
        public float Width { get; }

        /// <summary>Whether the point (room frame) lies in the zone: no farther back than the wall's point, no farther in than <see cref="Depth"/>, within half the width of its middle.</summary>
        public bool Contains(float x, float z)
        {
            float dx = x - X;
            float dz = z - Z;
            float along = dx * DirX + dz * DirZ;
            float across = -dx * DirZ + dz * DirX;
            return along >= 0f && along <= Depth && Math.Abs(across) <= Width * 0.5f;
        }

        public bool Equals(SpikeDeadZone other) =>
            X == other.X && Z == other.Z && DirX == other.DirX && DirZ == other.DirZ && Depth == other.Depth && Width == other.Width;

        public override bool Equals(object obj) => obj is SpikeDeadZone other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(X, Z, DirX, DirZ, Depth, Width);
    }
}
