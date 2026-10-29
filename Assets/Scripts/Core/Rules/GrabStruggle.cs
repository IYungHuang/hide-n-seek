using System;

namespace HideNSeek.Core
{
    public enum GrabPhase
    {
        Holding,
        Escaped,
        KnockedDown
    }

    /// <summary>Tentative numbers; expect tuning after playtests.</summary>
    public sealed class GrabTuning
    {
        public float MaxSeconds = 2.5f;
        public float RhythmSeconds = 0.9f;
        public float LowGripFraction = 0.4f;
        public float SprintBurst = 1.8f;
        public float ProgressForcePerSecond = 300f;
        public float ObstacleGripFactor = 0.5f;
        public float StaminaPerSecond = 10f;
        public float SprintStaminaPerSecond = 25f;
        public float MinStaminaCost = 30f;
    }

    public struct StruggleInput
    {
        public float DeltaTime;

        /// <summary>The player's wanted move in world space, length 0..1.</summary>
        public Planar Push;

        public bool Sprint;

        /// <summary>The player's current drive force (N).</summary>
        public float PushForce;

        /// <summary>Points from the oni to the player.</summary>
        public Planar AwayFromOni;

        public bool OniAgainstObstacle;
    }

    /// <summary>
    /// A grab as a struggle: the oni's grip breathes between tight and loose, the player pushes away to build escape
    /// progress, and the time cap ends it in a knockdown. No input, or pushing the wrong way, gains nothing.
    /// </summary>
    public sealed class GrabStruggle
    {
        private readonly float fullGrip;
        private readonly GrabTuning tuning;
        private bool obstacle;

        public GrabPhase Phase { get; private set; }
        public float Elapsed { get; private set; }
        public float Progress { get; private set; }
        public float StaminaSpent { get; private set; }

        public GrabStruggle(float fullGrip, GrabTuning tuning)
        {
            this.fullGrip = fullGrip;
            this.tuning = tuning;
        }

        public float Grip
        {
            get
            {
                float wave = 0.5f + 0.5f * (float)Math.Cos(2.0 * Math.PI * Elapsed / tuning.RhythmSeconds);
                float grip = fullGrip * (tuning.LowGripFraction + (1f - tuning.LowGripFraction) * wave);
                return obstacle ? grip * tuning.ObstacleGripFactor : grip;
            }
        }

        public bool IsLoose => Grip <= fullGrip * (tuning.LowGripFraction + 0.15f);

        public float RemainingMinimumCost => Math.Max(0f, tuning.MinStaminaCost - StaminaSpent);

        public float Step(in StruggleInput input)
        {
            float dt = input.DeltaTime;
            if (Phase != GrabPhase.Holding || float.IsNaN(dt) || dt <= 0f)
            {
                return 0f;
            }

            obstacle = input.OniAgainstObstacle;
            float alignment = Alignment(input.Push, input.AwayFromOni);
            float cost = 0f;
            if (alignment > 0f)
            {
                float push = input.PushForce * alignment * (input.Sprint ? tuning.SprintBurst : 1f);
                Progress = Math.Min(1f, Progress + Math.Max(0f, push - Grip) / tuning.ProgressForcePerSecond * dt);
                cost = (tuning.StaminaPerSecond + (input.Sprint ? tuning.SprintStaminaPerSecond : 0f)) * dt;
                StaminaSpent += cost;
            }

            Elapsed += dt;
            if (Progress >= 1f)
            {
                Phase = GrabPhase.Escaped;
            }
            else if (Elapsed >= tuning.MaxSeconds)
            {
                Phase = GrabPhase.KnockedDown;
            }

            return cost;
        }

        public void BreakFree()
        {
            if (Phase == GrabPhase.Holding)
            {
                Phase = GrabPhase.Escaped;
            }
        }

        private static float Alignment(Planar push, Planar away)
        {
            float pl = push.Length;
            float al = away.Length;
            if (float.IsNaN(pl) || float.IsNaN(al) || pl <= 1e-6f || al <= 1e-6f)
            {
                return 0f;
            }

            float dot = (push.X * away.X + push.Z * away.Z) / (pl * al);
            return Math.Max(0f, dot) * Math.Min(1f, pl);
        }
    }
}
