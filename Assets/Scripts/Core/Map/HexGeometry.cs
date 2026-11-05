using System;

namespace HideNSeek.Core
{
    /// <summary>Where cells are in the world and how big a room is: the numbers the rooms are built with, for rules that need them.</summary>
    public static class HexGeometry
    {
        /// <summary>Circumradius of a room's floor (centre to corner), metres.</summary>
        public const float Radius = 7.5f;

        /// <summary>The middle of a cell on the closed-up floor (x, z), the exact spacing the maze is built with (12.99 m, not 13).</summary>
        public static (float X, float Z) CellCenter(HexCell cell)
        {
            return (Radius * (float)Math.Sqrt(3.0) * (cell.Q + cell.R * 0.5f), Radius * 1.5f * cell.R);
        }
    }
}
