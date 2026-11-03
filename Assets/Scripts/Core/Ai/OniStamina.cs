using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// One kind of oni's wind, as data (the user's call, 2026-11-03: how a spent oni runs, walks and recovers is a trait of the
    /// kind, not a rule for every oni; <see cref="OniArchetypeDefinition.Stamina"/>). Seconds are seconds of a full chase.
    /// </summary>
    public sealed class OniStaminaSpec
    {
        /// <summary>Seconds of full chase in a full tank.</summary>
        public float MaxSeconds = 8f;
        public float DrainPerSecond = 1f;
        /// <summary>Refill per second at rest (not chasing, after <see cref="RestDelaySeconds"/>).</summary>
        public float RegenPerSecond = 1f;
        /// <summary>The share of the tank it needs back before it runs again.</summary>
        public float RecoverFraction = 0.5f;
        /// <summary>Refill per second while it keeps chasing exhausted, at a walk.</summary>
        public float WalkingRegenPerSecond = 0.5f;

        /// <summary>Seconds after a chase ends before resting refill starts.</summary>
        public float RestDelaySeconds = 1.5f;

        /// <summary>Above this share of the tank the body gives everything; below it the effort falls toward <see cref="LowEffort"/>.</summary>
        public float FullEffortAbove = 0.5f;

        /// <summary>The effort just before it runs dry (spent: 0).</summary>
        public float LowEffort = 0.2f;

        /// <summary>The values every kind had before kinds carried their own (8 s, 1 / 1 per second, half, walking 0.5, 1.5 s).</summary>
        public static OniStaminaSpec Default() => new OniStaminaSpec();
    }

    /// <summary>
    /// The oni's wind: chasing drains it, anything else refills it. Running dry makes it exhausted until it has
    /// recovered half, so a long chase always ends with the oni spent and the player able to get away.
    /// A spent oni that keeps chasing only walks (patrol speed), and a body walking after a sprint gets its breath back,
    /// more slowly than one at rest (the user's pick, 2026-11-03: it keeps following at a walk and catches its breath, as a
    /// person would, rather than standing to pant or never recovering): <see cref="WalkingRegenPerSecond"/>, half the resting
    /// rate by default, a stated model. With the default numbers a chase runs in waves (8 s fast, 8 s walking, 4 s fast); each kind
    /// of oni carries its own numbers (<see cref="OniStaminaSpec"/>).
    /// </summary>
    public sealed class OniStamina : IEndurance
    {
        public float MaxSeconds = 8f;
        public float DrainPerSecond = 1f;
        public float RegenPerSecond = 1f;
        public float RecoverFraction = 0.5f;

        /// <summary>Refill per second while it keeps chasing exhausted, at a walk (half of <see cref="RegenPerSecond"/>).</summary>
        public float WalkingRegenPerSecond = 0.5f;

        /// <summary>Seconds after a chase ends before resting refill starts (the runtime waits this long).</summary>
        public float RestDelaySeconds = 1.5f;

        public float FullEffortAbove = 0.5f;
        public float LowEffort = 0.2f;
        private float sinceExertion = float.MaxValue;

        public OniStamina()
        {
        }

        public OniStamina(OniStaminaSpec spec)
        {
            Configure(spec);
        }

        /// <summary>Takes one kind's numbers and starts full.</summary>
        public void Configure(OniStaminaSpec spec)
        {
            if (spec == null)
            {
                return;
            }

            MaxSeconds = spec.MaxSeconds;
            DrainPerSecond = spec.DrainPerSecond;
            RegenPerSecond = spec.RegenPerSecond;
            RecoverFraction = spec.RecoverFraction;
            WalkingRegenPerSecond = spec.WalkingRegenPerSecond;
            RestDelaySeconds = spec.RestDelaySeconds;
            FullEffortAbove = spec.FullEffortAbove;
            LowEffort = spec.LowEffort;
            Reset();
        }

        public float Current { get; private set; } = 8f;
        public bool IsExhausted { get; private set; }
        public float Ratio => MaxSeconds <= 0f ? 0f : Current / MaxSeconds;

        public bool IsSpent => IsExhausted;

        /// <summary>All out above <see cref="FullEffortAbove"/> of the tank, falling to <see cref="LowEffort"/> as it runs dry, 0 once spent.</summary>
        public float Effort
        {
            get
            {
                if (IsExhausted) return 0f;
                float ratio = Ratio;
                if (ratio >= FullEffortAbove || FullEffortAbove <= 0f) return 1f;
                return LowEffort + (1f - LowEffort) * (ratio / FullEffortAbove);
            }
        }

        /// <summary>
        /// The endurance step: a chase or a grab draws on the wind (and a spent body that keeps chasing gets it back at a walk);
        /// walking or standing refills it once <see cref="RestDelaySeconds"/> have passed since the last effort.
        /// </summary>
        public void Tick(float dt, Exertion exertion)
        {
            bool effort = exertion == Exertion.Chase || exertion == Exertion.Hold;
            if (effort)
            {
                sinceExertion = 0f;
                Tick(dt, true);
                return;
            }

            sinceExertion = sinceExertion >= float.MaxValue ? sinceExertion : sinceExertion + dt;
            if (sinceExertion >= RestDelaySeconds)
            {
                Tick(dt, false);
            }
        }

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
            sinceExertion = float.MaxValue;
        }
    }
}
