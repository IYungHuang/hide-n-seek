using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// Pure directional locomotion gait mixer for the Survivor's 8-clip Direct BlendTree
    /// (Idle, Walking, Running, FastRun, WalkBack, RunBack, SideStepRight, SideStepLeft).
    /// </summary>
    public static class SurvivorLocomotion
    {
        public const string WeightIdle = "WIdle";
        public const string WeightWalk = "WWalk";
        public const string WeightRun = "WRun";
        public const string WeightFastRun = "WFastRun";
        public const string WeightWalkBack = "WWalkBack";
        public const string WeightRunBack = "WRunBack";
        public const string WeightSideRight = "WSideRight";
        public const string WeightSideLeft = "WSideLeft";

        public const string LocoRateParam = "LocoRate";

        public const float WalkSpeed = 1.4f;
        public const float RunSpeed = 3.5f;
        public const float FastRunSpeed = 6.0f;
        public const float WalkBackSpeed = 1.28f;
        public const float RunBackSpeed = 3.59f;
        public const float SideStepSpeed = 3.0f;

        public readonly struct Weights
        {
            public readonly float Idle;
            public readonly float Walk;
            public readonly float Run;
            public readonly float FastRun;
            public readonly float WalkBack;
            public readonly float RunBack;
            public readonly float SideRight;
            public readonly float SideLeft;

            public Weights(
                float idle,
                float walk,
                float run,
                float fastRun,
                float walkBack,
                float runBack,
                float sideRight,
                float sideLeft)
            {
                Idle = idle;
                Walk = walk;
                Run = run;
                FastRun = fastRun;
                WalkBack = walkBack;
                RunBack = runBack;
                SideRight = sideRight;
                SideLeft = sideLeft;
            }
        }

        public static Weights Mix(float localForward, float localRight)
        {
            float speedSq = localForward * localForward + localRight * localRight;
            if (speedSq < 1e-6f)
            {
                return new Weights(1f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            }

            float speed = (float)Math.Sqrt(speedSq);
            float cosSq = (localForward * localForward) / speedSq;
            float sinSq = (localRight * localRight) / speedSq;

            float idle = 0f;
            float walk = 0f;
            float run = 0f;
            float fastRun = 0f;
            float walkBack = 0f;
            float runBack = 0f;
            float sideRight = 0f;
            float sideLeft = 0f;

            if (localForward >= 0f)
            {
                if (speed <= WalkSpeed)
                {
                    float t = speed / WalkSpeed;
                    idle += cosSq * (1f - t);
                    walk += cosSq * t;
                }
                else if (speed <= RunSpeed)
                {
                    float t = (speed - WalkSpeed) / (RunSpeed - WalkSpeed);
                    walk += cosSq * (1f - t);
                    run += cosSq * t;
                }
                else
                {
                    float t = Clamp01((speed - RunSpeed) / (FastRunSpeed - RunSpeed));
                    run += cosSq * (1f - t);
                    fastRun += cosSq * t;
                }
            }
            else
            {
                if (speed <= WalkBackSpeed)
                {
                    float t = speed / WalkBackSpeed;
                    idle += cosSq * (1f - t);
                    walkBack += cosSq * t;
                }
                else
                {
                    float t = Clamp01((speed - WalkBackSpeed) / (RunBackSpeed - WalkBackSpeed));
                    walkBack += cosSq * (1f - t);
                    runBack += cosSq * t;
                }
            }

            float sideT = Clamp01(speed / SideStepSpeed);
            idle += sinSq * (1f - sideT);
            if (localRight >= 0f)
            {
                sideRight += sinSq * sideT;
            }
            else
            {
                sideLeft += sinSq * sideT;
            }

            return new Weights(idle, walk, run, fastRun, walkBack, runBack, sideRight, sideLeft);
        }

        public static float PlaybackRate(float localForward, float localRight)
        {
            float speedSq = localForward * localForward + localRight * localRight;
            if (speedSq < 1e-6f)
            {
                return 1f;
            }

            float speed = (float)Math.Sqrt(speedSq);
            Weights w = Mix(localForward, localRight);
            float naturalSpeed =
                w.Walk * WalkSpeed +
                w.Run * RunSpeed +
                w.FastRun * FastRunSpeed +
                w.WalkBack * WalkBackSpeed +
                w.RunBack * RunBackSpeed +
                (w.SideRight + w.SideLeft) * SideStepSpeed;
            if (naturalSpeed <= 0.1f)
            {
                return 1f;
            }

            float ratio = speed / naturalSpeed;
            return ratio < 0.85f ? 0.85f : (ratio > 2.15f ? 2.15f : ratio);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
