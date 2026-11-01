using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// A hand holding on to something: a spring and damper, critically damped, that pulls a held point toward where the hand
    /// is, with a force that never exceeds what the arms can give (D-059, D-061). The oni's grip on a player and a
    /// player's grip on a prop are both this. The time constant is the model's choice, not a measurement.
    /// </summary>
    public static class GripSpring
    {
        /// <summary>Seconds the spring takes to settle (critically damped). The oni's grip used 0.1 s first; the props use the same.</summary>
        public const float Seconds = 0.1f;

        /// <summary>
        /// F = m w^2 error - 2 m w v, w = 1 / seconds, its length at most <paramref name="limit"/> (N).
        /// <paramref name="error"/> is where the hand wants the held point minus where it is; <paramref name="relativeVelocity"/>
        /// the held point's velocity minus the hand's. <paramref name="mass"/> is the reduced mass of the two bodies (when one
        /// does not move, the other's mass).
        /// </summary>
        public static Vector3 Force(Vector3 error, Vector3 relativeVelocity, float mass, float seconds, float limit)
        {
            float omega = 1f / seconds;
            Vector3 force = mass * omega * omega * error - 2f * mass * omega * relativeVelocity;
            return Vector3.ClampMagnitude(force, limit);
        }

        /// <summary>The reduced mass of two bodies that both move: m1 m2 / (m1 + m2).</summary>
        public static float ReducedMass(float a, float b)
        {
            return a * b / (a + b);
        }
    }
}
