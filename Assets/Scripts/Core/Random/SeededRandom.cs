using System;

namespace HideNSeek.Core
{
    /// <summary>SplitMix64 generator. Integer-only math, so results match on every platform.</summary>
    public sealed class SeededRandom : IRandom
    {
        private ulong state;

        public SeededRandom(ulong seed)
        {
            state = seed;
        }

        /// <summary>Derives an independent stream (e.g. per floor) from this seed and a salt.</summary>
        public static SeededRandom Derive(ulong seed, ulong salt)
        {
            SeededRandom mixer = new SeededRandom(seed ^ (salt * 0x9E3779B97F4A7C15UL));
            return new SeededRandom(mixer.NextUInt64());
        }

        public ulong NextUInt64()
        {
            state += 0x9E3779B97F4A7C15UL;
            ulong z = state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            }

            return (int)(NextUInt64() % (ulong)maxExclusive);
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            }

            return minInclusive + NextInt(maxExclusive - minInclusive);
        }

        public float NextFloat()
        {
            // 24 high bits -> exactly representable float in [0, 1).
            return (NextUInt64() >> 40) / 16777216f;
        }
    }
}
