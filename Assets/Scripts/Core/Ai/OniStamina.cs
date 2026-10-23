using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// The oni's wind: chasing drains it, anything else refills it. Running dry makes it exhausted until it has
    /// recovered half, so a long chase always ends with the oni spent and the player able to get away.
    /// </summary>
    public sealed class OniStamina
    {
        public float MaxSeconds = 8f;
        public float DrainPerSecond = 1f;
        public float RegenPerSecond = 1f;
        public float RecoverFraction = 0.5f;

        public float Current { get; private set; } = 8f;
        public bool IsExhausted { get; private set; }
        public float Ratio => MaxSeconds <= 0f ? 0f : Current / MaxSeconds;

        public void Tick(float dt, bool chasing)
        {
            if (chasing)
            {
                Current = Math.Max(0f, Current - DrainPerSecond * dt);
                if (Current <= 0f)
                {
                    IsExhausted = true;
                }
            }
            else
            {
                Current = Math.Min(MaxSeconds, Current + RegenPerSecond * dt);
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
