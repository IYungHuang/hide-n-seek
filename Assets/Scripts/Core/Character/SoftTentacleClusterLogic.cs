using System;

namespace HideNSeek.Core
{
    public enum TentacleRole
    {
        IdleSlither,
        ReachTrack,
        StrikeCrack
    }

    public struct TentacleClusterConfig
    {
        public float ReachRangeMeters;
        public float StrikeRangeMeters;
        public int MaxSimultaneousReachers;
        public float StrikeCooldownSeconds;
        public float PerTentacleStrikeCooldownSeconds;
        public float StrikeDurationSeconds;
        public float HitRadiusMeters;
        public float ReachStrength;

        public static TentacleClusterConfig Default => new TentacleClusterConfig
        {
            ReachRangeMeters = 2.6f,
            StrikeRangeMeters = 2.0f,
            MaxSimultaneousReachers = 2,
            StrikeCooldownSeconds = 1.4f,
            PerTentacleStrikeCooldownSeconds = 3.0f,
            StrikeDurationSeconds = 0.65f,
            HitRadiusMeters = 0.35f,
            ReachStrength = 0.88f
        };
    }

    public struct TentacleMemberState
    {
        public TentacleRole Role;
        public float StrikeTimer;
        public float StrikeElapsed;
        public float StrikeCooldown;
        public bool StrikeHitConsumed;
        public bool JustTriggeredStrike;
        public bool JustHitTarget;
        public SpringVec3 AssignedTarget;
    }

    /// <summary>
    /// Pure, engine-free multi-tentacle role coordinator.
    /// Assigns closest tentacles to <see cref="TentacleRole.ReachTrack"/> or alternating
    /// <see cref="TentacleRole.StrikeCrack"/> while keeping the remaining members in organic slither.
    /// </summary>
    public sealed class SoftTentacleClusterLogic
    {
        private readonly TentacleMemberState[] states;
        private readonly float[] distances;
        private readonly bool[] picked;

        public int Count => states.Length;
        public TentacleClusterConfig Config { get; set; }
        public float GlobalStrikeCooldown { get; private set; }
        public int TotalStrikesTriggered { get; private set; }
        public int TotalHitsRegistered { get; private set; }

        public SoftTentacleClusterLogic(int tentacleCount, TentacleClusterConfig config)
        {
            if (tentacleCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tentacleCount));
            }

            Config = config;
            states = new TentacleMemberState[tentacleCount];
            distances = new float[tentacleCount];
            picked = new bool[tentacleCount];

            for (int i = 0; i < tentacleCount; i++)
            {
                states[i].Role = TentacleRole.IdleSlither;
            }
        }

        public TentacleMemberState GetState(int index) => states[index];

        public void Step(
            float dt,
            SpringVec3[] rootPositions,
            SpringVec3[] tipPositions,
            SpringVec3? targetWorldPos,
            bool allowStrike = true)
        {
            int n = states.Length;
            if (n == 0 || dt <= 0f)
            {
                return;
            }

            if (GlobalStrikeCooldown > 0f)
            {
                GlobalStrikeCooldown = Math.Max(0f, GlobalStrikeCooldown - dt);
            }

            for (int i = 0; i < n; i++)
            {
                states[i].JustTriggeredStrike = false;
                states[i].JustHitTarget = false;
                picked[i] = false;

                if (states[i].StrikeCooldown > 0f)
                {
                    states[i].StrikeCooldown = Math.Max(0f, states[i].StrikeCooldown - dt);
                }

                if (states[i].Role == TentacleRole.StrikeCrack)
                {
                    states[i].StrikeTimer = Math.Max(0f, states[i].StrikeTimer - dt);
                    states[i].StrikeElapsed += dt;

                    float hitStart = Config.StrikeDurationSeconds * 0.25f;
                    float hitEnd = Config.StrikeDurationSeconds * 0.80f;
                    if (targetWorldPos.HasValue
                        && !states[i].StrikeHitConsumed
                        && states[i].StrikeElapsed >= hitStart
                        && states[i].StrikeElapsed <= hitEnd
                        && tipPositions != null
                        && i < tipPositions.Length)
                    {
                        float tipDist = SpringVec3.Distance(tipPositions[i], targetWorldPos.Value);
                        if (tipDist <= Config.HitRadiusMeters)
                        {
                            states[i].StrikeHitConsumed = true;
                            states[i].JustHitTarget = true;
                            TotalHitsRegistered++;
                        }
                    }

                    if (states[i].StrikeTimer <= 0f)
                    {
                        states[i].Role = TentacleRole.IdleSlither;
                    }
                }
            }

            if (!targetWorldPos.HasValue || rootPositions == null || rootPositions.Length < n)
            {
                for (int i = 0; i < n; i++)
                {
                    if (states[i].Role != TentacleRole.StrikeCrack)
                    {
                        states[i].Role = TentacleRole.IdleSlither;
                    }
                }

                return;
            }

            SpringVec3 target = targetWorldPos.Value;
            for (int i = 0; i < n; i++)
            {
                distances[i] = SpringVec3.Distance(rootPositions[i], target);
            }

            // 1. Strike selection: closest eligible non-striking tentacle within StrikeRangeMeters
            if (allowStrike && GlobalStrikeCooldown <= 0f)
            {
                int bestStrikeIdx = -1;
                float bestStrikeDist = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    if (states[i].Role == TentacleRole.StrikeCrack)
                    {
                        continue;
                    }

                    if (states[i].StrikeCooldown <= 0f
                        && distances[i] <= Config.StrikeRangeMeters
                        && distances[i] < bestStrikeDist)
                    {
                        bestStrikeDist = distances[i];
                        bestStrikeIdx = i;
                    }
                }

                if (bestStrikeIdx >= 0)
                {
                    states[bestStrikeIdx].Role = TentacleRole.StrikeCrack;
                    states[bestStrikeIdx].StrikeTimer = Config.StrikeDurationSeconds;
                    states[bestStrikeIdx].StrikeElapsed = 0f;
                    states[bestStrikeIdx].StrikeHitConsumed = false;
                    states[bestStrikeIdx].StrikeCooldown = Config.PerTentacleStrikeCooldownSeconds;
                    states[bestStrikeIdx].JustTriggeredStrike = true;
                    states[bestStrikeIdx].AssignedTarget = target;
                    GlobalStrikeCooldown = Config.StrikeCooldownSeconds;
                    TotalStrikesTriggered++;
                }
            }

            // 2. Reach selection: up to MaxSimultaneousReachers closest non-striking tentacles within ReachRangeMeters
            int reachCap = Math.Max(0, Config.MaxSimultaneousReachers);
            for (int r = 0; r < reachCap; r++)
            {
                int bestReachIdx = -1;
                float bestReachDist = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    if (picked[i] || states[i].Role == TentacleRole.StrikeCrack)
                    {
                        continue;
                    }

                    if (distances[i] <= Config.ReachRangeMeters && distances[i] < bestReachDist)
                    {
                        bestReachDist = distances[i];
                        bestReachIdx = i;
                    }
                }

                if (bestReachIdx < 0)
                {
                    break;
                }

                picked[bestReachIdx] = true;
                states[bestReachIdx].Role = TentacleRole.ReachTrack;
                states[bestReachIdx].AssignedTarget = target;
            }

            // 3. Remaining non-striking tentacles stay in organic slither
            for (int i = 0; i < n; i++)
            {
                if (!picked[i] && states[i].Role != TentacleRole.StrikeCrack)
                {
                    states[i].Role = TentacleRole.IdleSlither;
                }
            }
        }
    }
}
