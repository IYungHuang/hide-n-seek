using System;

namespace HideNSeek.Core
{
    /// <summary>Field-of-view test in the XZ plane. Occlusion by walls and doors is the engine layer's job.</summary>
    public static class VisionCone
    {
        public static bool Contains(
            float originX, float originZ,
            float facingX, float facingZ,
            float targetX, float targetZ,
            float halfAngleDegrees, float range)
        {
            double facingLength = Math.Sqrt(facingX * facingX + facingZ * facingZ);
            if (facingLength < 1e-6)
            {
                return false;
            }

            double dx = targetX - originX;
            double dz = targetZ - originZ;
            double distance = Math.Sqrt(dx * dx + dz * dz);
            if (distance > range)
            {
                return false;
            }

            if (distance < 1e-6)
            {
                return true;
            }

            double cos = (dx * facingX + dz * facingZ) / (distance * facingLength);
            double limit = Math.Cos(halfAngleDegrees * Math.PI / 180.0);
            return cos >= limit - 1e-6;
        }
    }
}
