using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// An oni on its guard (the user's call, 2026-11-05): it has thrown someone or knocked them down and may not touch them yet, so it walks slowly around
    /// them with its eyes on them. It walks along a circle of <see cref="KeepDistance"/> metres, bending toward the body when farther
    /// than that and away when nearer; which way round is the caller's (<c>side</c>, it turns back at a wall).
    /// </summary>
    public static class WatchRules
    {
        /// <summary>How far off it keeps (m, axis to axis): far enough for the widest kind, a Breaker, to pass the head of someone lying down (0.85 + 0.79 + 0.2).</summary>
        public const float KeepDistance = 2f;

        /// <summary>The slow walk (m/s), under every kind's patrol speed.</summary>
        public const float Speed = 1f;

        /// <summary>Nearer than its distance it gets back out fast (degrees off the circle per metre), up to straight away from the body.</summary>
        public const float BackOutPerMetre = 150f;

        /// <summary>The most its way bends off the circle (degrees): at 90 it would walk straight at the body.</summary>
        public const float MaxBendDegrees = 35f;

        /// <summary>Degrees of bend per metre off the circle.</summary>
        public const float BendPerMetre = 40f;

        /// <summary>The way to walk (a unit vector), given the flat vector to the body and which way round (+1 or -1).</summary>
        public static Planar Heading(float toX, float toZ, int side)
        {
            double distance = Math.Sqrt(toX * toX + toZ * toZ);
            if (distance < 1e-4)
            {
                return new Planar(1f, 0f);
            }

            double x = toX / distance;
            double z = toZ / distance;
            double off = distance - KeepDistance;
            double bend = (off >= 0 ? Math.Min(MaxBendDegrees, off * BendPerMetre) : Math.Max(-90.0, off * BackOutPerMetre)) * Math.PI / 180.0;
            double tangentX = -z * side;
            double tangentZ = x * side;
            return new Planar((float)(tangentX * Math.Cos(bend) + x * Math.Sin(bend)), (float)(tangentZ * Math.Cos(bend) + z * Math.Sin(bend)));
        }
    }
}
