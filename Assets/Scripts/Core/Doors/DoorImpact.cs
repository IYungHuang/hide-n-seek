using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// Shouldering a swing door open takes a fixed kick (its weight and spring), so the more momentum a body brings the
    /// smaller the share of speed it loses, and the louder the bang.
    /// </summary>
    public static class DoorImpact
    {
        // Momentum (kg m/s) of a 70 kg player walking (2.8), running (4.6) and sprinting (6 m/s, what a sprint reaches
        // over a few metres), matched to the door noise those gaits always made: 0.1, 0.35 and 1.
        private const float WalkMomentum = 196f;
        private const float RunMomentum = 322f;
        private const float SlamMomentum = 420f;

        /// <summary>Speed lost to the door: its kick spread over the body's mass, never more than the body had.</summary>
        public static float SpeedLoss(float openImpulse, float mass, float speed)
        {
            if (mass <= 0f || speed <= 0f)
            {
                return 0f;
            }

            return Math.Min(speed, openImpulse / mass);
        }

        public static float Loudness(float momentum)
        {
            if (momentum <= 0f)
            {
                return 0f;
            }

            if (momentum <= WalkMomentum)
            {
                return 0.1f * momentum / WalkMomentum;
            }

            if (momentum <= RunMomentum)
            {
                return 0.1f + 0.25f * (momentum - WalkMomentum) / (RunMomentum - WalkMomentum);
            }

            if (momentum <= SlamMomentum)
            {
                return 0.35f + 0.65f * (momentum - RunMomentum) / (SlamMomentum - RunMomentum);
            }

            return 1f;
        }
    }
}
