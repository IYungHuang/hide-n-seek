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

        /// <summary>Gravitational acceleration (m/s2) the soles' grip is worked out with: the same g the props use.</summary>
        public const float Gravity = 9.81f;

        /// <summary>
        /// The most horizontal force the soles can pass to the floor before they slip: sole friction * weight * surface traction.
        /// The legs can ask for more (a heavy brake); the floor does not give it.
        /// </summary>
        public static float TractionLimit(BodySpec body, float surfaceTraction = 1f)
        {
            return body.Strength.SoleFriction * Math.Max(0.05f, surfaceTraction) * body.Mass * Gravity;
        }

        /// <summary>The hardest a body can slow down: its brake, unless the soles slip first (<see cref="TractionLimit"/>).</summary>
        public static float BrakeAccel(BodySpec body, float surfaceTraction = 1f)
        {
            return body.Mass > 0f ? Math.Min(body.BrakeForce, TractionLimit(body, surfaceTraction)) / body.Mass : 0f;
        }

        /// <summary>
        /// The horizontal force (N) the legs put on the body over one step of <paramref name="dt"/> so the velocity goes from
        /// <paramref name="current"/> toward <paramref name="wanted"/>. The split is <see cref="Step"/>'s: a change that works
        /// against the motion is limited by the brake force, any other by the drive force (scaled by <see cref="Effort"/>);
        /// the whole force is also limited by <see cref="TractionLimit"/>, and never exceeds what one step to
        /// <paramref name="wanted"/> needs (no overshoot). Apply it as a force and let the engine integrate.
        /// </summary>
        public static Planar LegForce(Planar current, Planar wanted, BodySpec body, float effort, float dt, float surfaceTraction = 1f)
        {
            float dx = wanted.X - current.X;
            float dz = wanted.Z - current.Z;
            float gap = (float)Math.Sqrt(dx * dx + dz * dz);
            if (gap <= 0f || body.Mass <= 0f || dt <= 0f)
            {
                return default;
            }

            float limit = dx * current.X + dz * current.Z < 0f ? body.BrakeForce : Effort.DriveForce(body.DriveForce, effort);
            limit = Math.Min(limit, TractionLimit(body, surfaceTraction));
            float needed = gap * body.Mass / dt;
            float magnitude = Math.Min(limit, needed);
            float scale = magnitude / gap;
            return new Planar(dx * scale, dz * scale);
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
