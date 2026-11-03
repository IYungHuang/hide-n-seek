using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// The oni's wind: chasing drains it, anything else refills it. Running dry makes it exhausted until it has
    /// recovered half, so a long chase always ends with the oni spent and the player able to get away.
    /// A spent oni that keeps chasing only walks (patrol speed), and a body walking after a sprint gets its breath back,
    /// more slowly than one at rest (the user's pick, 2026-11-03: it keeps following at a walk and catches its breath, as a
    /// person would, rather than standing to pant or never recovering): <see cref="WalkingRegenPerSecond"/>, half the resting
    /// rate, a stated model. So a chase runs in waves: 8 s at full tilt, 8 s walking, then 4 s again.
    /// </summary>
    public sealed class OniStamina
    {
        public float MaxSeconds = 8f;
        public float DrainPerSecond = 1f;
        public float RegenPerSecond = 1f;
        public float RecoverFraction = 0.5f;

        /// <summary>Refill per second while it keeps chasing exhausted, at a walk (half of <see cref="RegenPerSecond"/>).</summary>
        public float WalkingRegenPerSecond = 0.5f;

        public float Current { get; private set; } = 8f;
        public bool IsExhausted { get; private set; }
        public float Ratio => MaxSeconds <= 0f ? 0f : Current / MaxSeconds;

        public void Tick(float dt, bool chasing)
        {
            if (chasing && !IsExhausted)
            {
                Current = Math.Max(0f, Current - DrainPerSecond * dt);
                if (Current <= 0f)
                {
                    IsExhausted = true;
                }
            }
            else
            {
                float regen = chasing ? WalkingRegenPerSecond : RegenPerSecond;
                Current = Math.Min(MaxSeconds, Current + regen * dt);
                if (IsExhausted && Current >= MaxSeconds * RecoverFraction)
                {
                    IsExhausted = false;
                }
            }
        }

        public void Reset()
        {
            Current = MaxSeconds;
            IsExhausted = false;
        }
    }
}
