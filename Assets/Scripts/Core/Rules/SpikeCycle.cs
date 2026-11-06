namespace HideNSeek.Core
{
    /// <summary>
    /// Room pressure while a player stays in one room: a safe countdown, then spikes stay raised for a while,
    /// then the countdown starts over. Leaving the room resets it. Engine-free; driven by <see cref="Tick"/>.
    /// </summary>
    public sealed class SpikeCycle
    {
        private float safeSeconds;
        private float raisedSeconds;
        private float phaseTime;

        public bool Raised { get; private set; }

        /// <summary>Seconds toward the next rise while safe; the full safe time while raised.</summary>
        public float StayTime => Raised ? safeSeconds : phaseTime;

        public SpikeCycle(float safeSeconds, float raisedSeconds)
        {
            this.safeSeconds = safeSeconds;
            this.raisedSeconds = raisedSeconds;
        }

        /// <summary>New durations for the running cycle; the clock keeps its place, so a shorter wait already passed rises on the next tick.</summary>
        public void SetDurations(float safe, float raised)
        {
            safeSeconds = safe;
            raisedSeconds = raised;
        }

        public void Reset()
        {
            Raised = false;
            phaseTime = 0f;
        }

        /// <summary>Advances the cycle. Returns true on the tick the spikes rise.</summary>
        public bool Tick(float deltaTime)
        {
            phaseTime += deltaTime;

            if (!Raised)
            {
                if (phaseTime < safeSeconds)
                {
                    return false;
                }

                Raised = true;
                phaseTime = 0f;
                return true;
            }

            if (phaseTime >= raisedSeconds)
            {
                Reset();
            }

            return false;
        }
    }
}
