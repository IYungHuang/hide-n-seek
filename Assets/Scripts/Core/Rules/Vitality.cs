using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// Health on a 0-100 scale. Integer HP so callers and tests keep counting whole points. At or below a quarter of
    /// the maximum the body is critical (too hurt to get up from a knockdown). Nothing here regenerates; only
    /// <see cref="Heal"/> from items raises it.
    /// </summary>
    public sealed class Vitality
    {
        public const int DefaultMax = 100;
        public const float CriticalFraction = 0.25f;

        public Vitality(int max = DefaultMax)
        {
            Reset(max);
        }

        public int Max { get; private set; }
        public int Current { get; private set; }

        public bool IsDown => Current <= 0;
        public int CriticalThreshold => (int)Math.Floor(Max * CriticalFraction);
        public bool IsCritical => Current <= CriticalThreshold;
        public float Ratio => Max <= 0 ? 0f : (float)Current / Max;

        /// <summary>Removes HP and returns how much was actually removed (0 for a non-positive amount or when already down).</summary>
        public int Damage(int amount)
        {
            if (amount <= 0 || Current <= 0)
            {
                return 0;
            }

            int removed = Math.Min(amount, Current);
            Current -= removed;
            return removed;
        }

        /// <summary>Restores HP up to the maximum and returns how much was actually restored. A downed body is not healed.</summary>
        public int Heal(int amount)
        {
            if (amount <= 0 || Current <= 0)
            {
                return 0;
            }

            int restored = Math.Min(amount, Max - Current);
            Current += restored;
            return restored;
        }

        public void Reset(int max)
        {
            Max = Math.Max(1, max);
            Current = Max;
        }
    }
}
