using System;

namespace HideNSeek.Core
{
    /// <summary>A flat (ground-plane) vector: X is east, Z is north.</summary>
    public struct Planar
    {
        public float X;
        public float Z;

        public Planar(float x, float z)
        {
            X = x;
            Z = z;
        }

        public float Length => (float)Math.Sqrt(X * X + Z * Z);
    }

    /// <summary>
    /// Inertia for every character: velocity chases the wanted velocity, limited by how hard the body can push
    /// (force / mass). Nobody starts, stops or turns instantly; heavy bodies do all three more slowly.
    /// </summary>
    public static class BodyMotion
    {
        /// <summary>
        /// One step toward <paramref name="desired"/>. A change that works against the current motion (slowing, stopping,
        /// the first part of a turn) uses <paramref name="brakeForce"/>; feet dig in harder than they push off. Anything
        /// else (getting going, speeding up, finishing a turn) uses <paramref name="driveForce"/>.
        /// </summary>
        public static Planar Step(Planar velocity, Planar desired, float mass, float driveForce, float brakeForce, float dt)
        {
            float dx = desired.X - velocity.X;
            float dz = desired.Z - velocity.Z;
            float gap = (float)Math.Sqrt(dx * dx + dz * dz);
            if (gap <= 0f || mass <= 0f || dt <= 0f)
            {
                return gap <= 0f ? desired : velocity;
            }

            float force = dx * velocity.X + dz * velocity.Z < 0f ? brakeForce : driveForce;
            float change = force / mass * dt;
            if (change >= gap)
            {
                return desired;
            }

            float scale = change / gap;
            return new Planar(velocity.X + dx * scale, velocity.Z + dz * scale);
        }

        /// <summary>
        /// The fastest a body can arrive at a corner <paramref name="distance"/> away and still make a
        /// <paramref name="turnDegrees"/> turn there: a straight line keeps full speed, a U-turn needs a stop.
        /// </summary>
        public static float ApproachSpeed(float topSpeed, float distance, float turnDegrees, float brakeAccel)
        {
            double cos = Math.Cos(turnDegrees * Math.PI / 180.0);
            double corner = topSpeed * (1.0 + cos) * 0.5;
            double speed = Math.Sqrt(Math.Max(0.0, corner * corner + 2.0 * brakeAccel * Math.Max(0f, distance)));
            return (float)Math.Min(topSpeed, Math.Max(0.0, speed));
        }
    }
}
