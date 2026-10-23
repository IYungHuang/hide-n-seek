using System;

namespace HideNSeek.Core
{
    public enum Gait
    {
        Idle,
        Walk,
        Run,
        Sprint
    }

    public static class GaitRules
    {
        /// <summary>Walk (held) beats sprint; sprint needs forward input and stamina, otherwise it falls back to run.</summary>
        public static Gait Resolve(bool moving, bool walkHeld, bool sprintHeldForward, bool canSprint)
        {
            if (!moving)
            {
                return Gait.Idle;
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

        /// <summary>Speed multiplier at zero stamina.</summary>
        public float CurveFloor = 0.45f;

        /// <summary>Larger k keeps speed high longer, then drops sharply near empty.</summary>
        public float CurveK = 6f;
    }

    /// <summary>Stamina pool: gaits drain or refill it, and low stamina slows running and sprinting on a log curve.</summary>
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

        /// <summary>Jumping needs some stamina left; the cost is clamped at zero.</summary>
        public bool TrySpendJump()
        {
            if (Current <= 0f)
            {
                return false;
            }

            Current = Math.Max(0f, Current - tuning.JumpCost);
            return true;
        }

        /// <summary>Walking ignores the curve (it is the way to recover); run and sprint slow as stamina falls.</summary>
        public float SpeedMultiplier(Gait gait)
        {
            if (gait == Gait.Walk || gait == Gait.Idle)
            {
                return 1f;
            }

            double k = tuning.CurveK;
            double shaped = Math.Log(1.0 + k * Ratio) / Math.Log(1.0 + k);
            return tuning.CurveFloor + (1f - tuning.CurveFloor) * (float)shaped;
        }
    }
}
