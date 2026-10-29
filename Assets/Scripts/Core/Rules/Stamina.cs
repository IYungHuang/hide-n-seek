using System;

namespace HideNSeek.Core
{
    public enum Gait
    {
        Idle,
        Walk,
        Run,
        Sprint,
        Crouch
    }

    public static class GaitRules
    {
        /// <summary>Walk (held) beats sprint; sprint needs forward input and stamina, otherwise it falls back to run.</summary>
        public static Gait Resolve(bool moving, bool walkHeld, bool sprintHeldForward, bool canSprint) =>
            Resolve(moving, walkHeld, sprintHeldForward, canSprint, false);

        /// <summary>A crouched body only creeps: it ignores walk and sprint.</summary>
        public static Gait Resolve(bool moving, bool walkHeld, bool sprintHeldForward, bool canSprint, bool crouched)
        {
            if (!moving)
            {
                return Gait.Idle;
            }

            if (crouched)
            {
                return Gait.Crouch;
            }

            if (walkHeld)
            {
                return Gait.Walk;
            }

            return sprintHeldForward && canSprint ? Gait.Sprint : Gait.Run;
        }
    }

    /// <summary>Tentative numbers; expect tuning after playtests.</summary>
    [Serializable]
    public sealed class StaminaTuning
    {
        public float Max = 100f;
        public float IdleRegenPerSecond = 15f;
        public float WalkRegenPerSecond = 8f;
        public float RunDrainPerSecond = 5f;
        public float SprintDrainPerSecond = 20f;
        public float JumpCost = 15f;
        public float SlideCost = 20f;

        /// <summary>Larger k keeps speed high longer, then drops sharply near empty.</summary>
        public float CurveK = 6f;
    }

    /// <summary>Stamina pool: gaits drain or refill it, and low stamina lowers effort on a log curve.</summary>
    public sealed class Stamina
    {
        private readonly StaminaTuning tuning;

        public float Current { get; private set; }
        public float Max => tuning.Max;
        public float Ratio => Max <= 0f ? 0f : Current / Max;
        public bool CanSprint => Current > 0f;

        public Stamina(StaminaTuning tuning)
        {
            this.tuning = tuning;
            Current = tuning.Max;
        }

        public void Reset() => Current = tuning.Max;

        public void Restore(float amount)
        {
            if (amount > 0f)
            {
                Current = Math.Min(tuning.Max, Current + amount);
            }
        }

        public void Tick(float deltaTime, Gait gait, StatModifiers modifiers)
        {
            float regen = modifiers.Multiplier(StatId.StaminaRegen);
            float delta;
            switch (gait)
            {
                case Gait.Idle:
                    delta = tuning.IdleRegenPerSecond * regen;
                    break;
                case Gait.Walk:
                case Gait.Crouch:
                    delta = tuning.WalkRegenPerSecond * regen;
                    break;
                case Gait.Run:
                    delta = -tuning.RunDrainPerSecond;
                    break;
                default:
                    delta = -tuning.SprintDrainPerSecond;
                    break;
            }

            Current = Math.Min(tuning.Max, Math.Max(0f, Current + delta * deltaTime));
        }

        /// <summary>Takes stamina out of the pool (clamped at 0) and returns how much was actually removed.</summary>
        public float Drain(float amount)
        {
            if (!(amount > 0f))
            {
                return 0f;
            }

            float removed = Math.Min(Current, amount);
            Current -= removed;
            return removed;
        }

        /// <summary>Jumping needs some stamina left; the cost is clamped at zero.</summary>
        public bool TrySpendJump() => TrySpend(tuning.JumpCost);

        /// <summary>Starting a slide needs some stamina left; the cost is clamped at zero.</summary>
        public bool TrySpendSlide() => TrySpend(tuning.SlideCost);

        private bool TrySpend(float cost)
        {
            if (Current <= 0f)
            {
                return false;
            }

            Current = Math.Max(0f, Current - cost);
            return true;
        }

        /// <summary>
        /// How much the body can still give (1 fresh, 0 spent), on a log curve that stays high for a while and drops
        /// sharply near empty. See <see cref="HideNSeek.Core.Effort"/> for what it does to speed and drive.
        /// </summary>
        public float Effort
        {
            get
            {
                double k = tuning.CurveK;
                return (float)(Math.Log(1.0 + k * Ratio) / Math.Log(1.0 + k));
            }
        }
    }
}
