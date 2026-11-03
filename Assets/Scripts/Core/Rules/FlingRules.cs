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
        /// <summary>The survivor's fall clip (Mixamo "Dying", the user's, 2026-11-03): it goes down face first and lies there.</summary>
        public const string FallClip = "Dying";

        /// <summary>The survivor's rise from lying face down (Mixamo "Getting Up", the user's second download, 2026-11-03).</summary>
        public const string RiseClip = "GettingUp2";

        /// <summary>When the fall clip has its head on the ground (s, at its own pace; <c>SurvivorDownMeasure</c>, pinned by a test).</summary>
        public const float FallGroundSeconds = 1.967f;

        /// <summary>When the rise clip stands (s, at its own pace; hips within 5 cm of the height they end at).</summary>
        public const float RiseStandSeconds = 5.000f;

        /// <summary>
        /// Both clips are paced as a body shot down and a weak body rising; a thrown body falls in about a second, so the fall plays
        /// twice as fast and the rise one and a half times (stated choices of the look, which set the rules' timing below).
        /// </summary>
        public const float FallPlayback = 2f;
        public const float RisePlayback = 1.5f;

        /// <summary>Seconds it lies still between landing and starting to get up.</summary>
        public const float LieSeconds = 0.5f;

        /// <summary>From the throw until it starts getting up: the fall to the ground and the lie.</summary>
        public static float DownSeconds => FallGroundSeconds / FallPlayback + LieSeconds;

        /// <summary>From starting to get up until it stands and can move.</summary>
        public static float RiseSeconds => RiseStandSeconds / RisePlayback;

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
