using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// How hard a dragging oni throws the player, and how a body lying on the floor slides (the user's call, 2026-11-03: the drag must
    /// end in a throw the player feels, landing and getting up as a body would). A stated model, no tuned numbers:
    /// <para>
    /// <b>The throw</b> is the oni's arms pushing the held body away from it through the whole of their reach with the most the
    /// hands can pass on (<see cref="PushRules.GripLimit"/>, measured strength), so the work F·d becomes the body's kinetic energy:
    /// Δv = sqrt(2 F d / m). It adds to the velocity the drag already gave the pair. A Stalker (grip limit 381 N, arm 0.57 m)
    /// throws a 70 kg survivor at about 2.5 m/s on top of the drag's 2 m/s.
    /// </para>
    /// <para>
    /// <b>Lying</b>, a body slides on the floor with the friction of clothing on concrete, <see cref="BodySpec.LyingFriction"/>
    /// (0.5, a stated value: fabric on concrete is quoted at 0.4-0.6), decelerating at μ g.
    /// </para>
    /// </summary>
    public static class FlingRules
    {
        /// <summary>Speed (m/s) the arms add to a body of <paramref name="mass"/> kg pushing with <paramref name="force"/> N through <paramref name="reach"/> m.</summary>
        public static float ArmPushSpeed(float force, float reach, float mass)
        {
            if (force <= 0f || reach <= 0f || mass <= 0f)
            {
                return 0f;
            }

            return (float)Math.Sqrt(2.0 * force * reach / mass);
        }

        /// <summary>The throw speed for <paramref name="thrower"/> throwing <paramref name="thrown"/> (arms only, on top of the pair's speed).</summary>
        public static float ThrowSpeed(BodySpec thrower, BodySpec thrown)
        {
            return ArmPushSpeed(PushRules.GripLimit(thrower.Strength), thrower.ArmReach, thrown.Mass);
        }

        /// <summary>The planar force (N) the floor puts on a lying body moving at <paramref name="speed"/>: kinetic friction, never more than stops it this step.</summary>
        public static float LyingFrictionForce(BodySpec body, float speed, float gravity, float deltaTime)
        {
            if (speed <= 0f || deltaTime <= 0f)
            {
                return 0f;
            }

            float friction = body.LyingFriction * body.Mass * gravity;
            return Math.Min(friction, body.Mass * speed / deltaTime);
        }

        /// <summary>How far (m) a lying body that starts at <paramref name="speed"/> slides before it stops.</summary>
        public static float SlideDistance(BodySpec body, float speed, float gravity)
        {
            float decel = body.LyingFriction * gravity;
            return decel <= 0f ? float.PositiveInfinity : speed * speed / (2f * decel);
        }
    }
}
