using System;

namespace HideNSeek.Core
{
    /// <summary>Tentative numbers; expect tuning after playtests.</summary>
    [Serializable]
    public sealed class SlideTuning
    {
        /// <summary>Speed (m/s) a sprint must have reached before it can drop into a slide.</summary>
        public float MinStartSpeed = 5f;

        /// <summary>Speed (m/s) added along the motion when the slide starts.</summary>
        public float Kick = 1.0f;

        /// <summary>Slowing (m/s2) while sliding; there is no drive and no steering.</summary>
        public float Friction = 4f;

        /// <summary>The slide ends below this speed and the body is left crouched.</summary>
        public float EndSpeed = 1.4f;

        public float MaxSeconds = 1.2f;

        /// <summary>How long the start of a slide counts as loud.</summary>
        public float NoiseSeconds = 0.6f;
    }

    /// <summary>A slide keeps the momentum it starts with (D-040), adds one kick, then only loses speed.</summary>
    public static class SlideRules
    {
        public static bool CanStart(float speed, Gait gait, SlideTuning tuning) =>
            gait == Gait.Sprint && speed >= tuning.MinStartSpeed;

        public static Planar Start(Planar velocity, SlideTuning tuning) => Resize(velocity, velocity.Length + tuning.Kick);

        public static Planar Step(Planar velocity, float deltaTime, SlideTuning tuning, float surfaceSlideFriction = 1f) =>
            Resize(velocity, Math.Max(0f, velocity.Length - tuning.Friction * Math.Max(0.05f, surfaceSlideFriction) * deltaTime));

        public static bool Ended(Planar velocity, float elapsed, SlideTuning tuning, float maxSecondsOverride = -1f) =>
            velocity.Length < tuning.EndSpeed || elapsed >= (maxSecondsOverride > 0f ? maxSecondsOverride : tuning.MaxSeconds);

        private static Planar Resize(Planar velocity, float speed)
        {
            float length = velocity.Length;
            if (length <= 0f)
            {
                return default;
            }

            float scale = speed / length;
            return new Planar(velocity.X * scale, velocity.Z * scale);
        }
    }
}
