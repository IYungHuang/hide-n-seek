namespace HideNSeek.Core
{
    /// <summary>Numbers of the aimed throw (D-054): a tap is the old fixed throw; holding builds speed from min to max.</summary>
    public sealed class ThrowTuning
    {
        /// <summary>Held shorter than this is a tap.</summary>
        public float TapSeconds = 0.2f;

        public float MinSpeed = 7f;

        public float MaxSpeed = 16f;

        /// <summary>Seconds of holding past the tap time until the throw is at full speed.</summary>
        public float ChargeSeconds = 1f;

        /// <summary>Speed of the old fixed throw.</summary>
        public float TapSpeed = 13f;

        /// <summary>Upward speed of the old fixed throw; other speeds scale it.</summary>
        public float TapLift = 3.2f;
    }

    /// <summary>How hard a held throw goes. Direction is the camera's; only strength is a rule.</summary>
    public static class ThrowRules
    {
        /// <summary>True for a quick press. A bad time (NaN, negative) counts as a tap.</summary>
        public static bool IsTap(float heldSeconds, ThrowTuning t)
        {
            return !(heldSeconds >= t.TapSeconds);
        }

        /// <summary>Launch speed in m/s.</summary>
        public static float Speed(float heldSeconds, ThrowTuning t)
        {
            if (IsTap(heldSeconds, t))
            {
                return t.TapSpeed;
            }

            float charge = (heldSeconds - t.TapSeconds) / t.ChargeSeconds;
            if (charge > 1f) charge = 1f;
            return t.MinSpeed + (t.MaxSpeed - t.MinSpeed) * charge;
        }

        /// <summary>Upward speed that goes with a launch speed.</summary>
        public static float Lift(float speed, ThrowTuning t)
        {
            return t.TapLift * speed / t.TapSpeed;
        }
    }
}
