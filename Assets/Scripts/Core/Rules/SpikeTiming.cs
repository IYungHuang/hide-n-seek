using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// How long a player's room timer runs: the base durations plus what each source of the game adds or takes away (a card, an item, a
    /// room's state). Anything that changes the timer registers here under its own key and takes it back the same way; no rule of the
    /// floor or the level writes the numbers. Engine-free.
    /// </summary>
    public sealed class SpikeTiming
    {
        private readonly Dictionary<object, (float Safe, float Raised)> sources = new Dictionary<object, (float, float)>();

        public SpikeTiming(float baseSafeSeconds, float baseRaisedSeconds)
        {
            BaseSafeSeconds = baseSafeSeconds;
            BaseRaisedSeconds = baseRaisedSeconds;
        }

        public float BaseSafeSeconds { get; set; }
        public float BaseRaisedSeconds { get; set; }

        /// <summary>Seconds in a room before the spikes rise, never below zero.</summary>
        public float SafeSeconds
        {
            get
            {
                float seconds = BaseSafeSeconds;
                foreach ((float safe, float _) in sources.Values)
                {
                    seconds += safe;
                }

                return Math.Max(0f, seconds);
            }
        }

        /// <summary>Seconds the spikes stay up, never below zero.</summary>
        public float RaisedSeconds
        {
            get
            {
                float seconds = BaseRaisedSeconds;
                foreach ((float _, float raised) in sources.Values)
                {
                    seconds += raised;
                }

                return Math.Max(0f, seconds);
            }
        }

        /// <summary>Sets what <paramref name="source"/> adds (negative to take away); setting it again replaces its earlier change.</summary>
        public void Adjust(object source, float safeDelta, float raisedDelta = 0f) => sources[source] = (safeDelta, raisedDelta);

        public void Clear(object source) => sources.Remove(source);

        public void ClearAll() => sources.Clear();
    }
}
