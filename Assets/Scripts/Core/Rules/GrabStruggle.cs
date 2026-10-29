using System;

namespace HideNSeek.Core
{
    public enum GrabPhase
    {
        Holding,
        Escaped,
        KnockedDown,

        /// <summary>A dragging oni let go and threw the player: a hit, no knockdown.</summary>
        Flung
    }

    /// <summary>Tentative numbers; expect tuning after playtests.</summary>
    public sealed class GrabTuning
    {
        public float MaxSeconds = 2.5f;
        public float RhythmSeconds = 0.9f;
        public float LowGripFraction = 0.4f;
        public float SprintBurst = 1.8f;
        public float ProgressForcePerSecond = 250f;

        /// <summary>The oni's full grip as a share of its drive force: a hand holds less than a body pushes.</summary>
        public float GripOfDrive = 0.8f;
        public float ObstacleGripFactor = 0.5f;
        public float StaminaPerSecond = 10f;
        public float SprintStaminaPerSecond = 25f;
        public float MinStaminaCost = 30f;
        public float PinLowGripFraction = 0.5f;
        public float MixedBearDownProgress = 0.3f;
        public float DragTellSeconds = 1.0f;
        public float DragSeconds = 1.5f;
        public float DragMeters = 3f;
        public float DragSpeed = 2f;
        public float ShoveGripFactor = 0.5f;
        public float ShoveGripSeconds = 1f;
        public float ShoveProgressCap = 0.95f;

        public float FullGrip(float oniDriveForce) => oniDriveForce * GripOfDrive;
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
        private float shoveTimer;

        public GrabPhase Phase { get; private set; }
        public float Elapsed { get; private set; }
        public float Progress { get; private set; }
        public float StaminaSpent { get; private set; }

        /// <summary>Escape progress gained per second on the last step (0 when pushing gets nothing): the feedback reads it.</summary>
        public float ProgressRate { get; private set; }

        public GrabStyle Style { get; }

        /// <summary>A middle-weight oni that got no progress by half time tightens its grip for the rest of the grab.</summary>
        public bool BoreDown { get; private set; }

        public float DragTravelled { get; private set; }

        private readonly float ease;

        /// <param name="ease">The difficulty's <see cref="DifficultyDefinition.GrabEase"/>: scales how fast a push builds progress.</param>
        public GrabStruggle(float fullGrip, GrabTuning tuning, GrabStyle style = GrabStyle.Mixed, float ease = 1f)
        {
            this.fullGrip = fullGrip;
            this.tuning = tuning;
            Style = style;
            this.ease = ease > 0f && !float.IsNaN(ease) ? ease : 1f;
        }

        /// <summary>A dragger holds still first: the struggle runs but nothing moves, and the tell is the player's warning.</summary>
        public bool IsDragTell => Style == GrabStyle.Drag && Phase == GrabPhase.Holding && Elapsed < tuning.DragTellSeconds;

        public bool IsDragging => Style == GrabStyle.Drag && Phase == GrabPhase.Holding && Elapsed >= tuning.DragTellSeconds;

        public DamageTier KnockdownTier => Style == GrabStyle.Pin || BoreDown ? DamageTier.Slam : DamageTier.Tackle;

        private float LowFraction => Style == GrabStyle.Pin || BoreDown ? tuning.PinLowGripFraction : tuning.LowGripFraction;

        public float Grip
        {
            get
            {
                float wave = 0.5f + 0.5f * (float)Math.Cos(2.0 * Math.PI * Elapsed / tuning.RhythmSeconds);
                float low = LowFraction;
                float grip = fullGrip * (low + (1f - low) * wave);
                if (obstacle)
                {
                    grip *= tuning.ObstacleGripFactor;
                }

                return shoveTimer > 0f ? grip * tuning.ShoveGripFactor : grip;
            }
        }

        public bool IsLoose => Grip <= fullGrip * (LowFraction + 0.15f);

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
            float before = Progress;
            if (alignment > 0f)
            {
                float push = input.PushForce * alignment * (input.Sprint ? tuning.SprintBurst : 1f);
                Progress = Math.Min(1f, Progress + Math.Max(0f, push - Grip) * ease / tuning.ProgressForcePerSecond * dt);
                cost = (tuning.StaminaPerSecond + (input.Sprint ? tuning.SprintStaminaPerSecond : 0f)) * dt;
                StaminaSpent += cost;
            }

            ProgressRate = (Progress - before) / dt;
            Elapsed += dt;
            shoveTimer = Math.Max(0f, shoveTimer - dt);
            if (Style == GrabStyle.Mixed && !BoreDown && Elapsed >= tuning.MaxSeconds / 2f && Progress < tuning.MixedBearDownProgress)
            {
                BoreDown = true;
            }

            if (Progress >= 1f)
            {
                Phase = GrabPhase.Escaped;
            }
            else if (Style == GrabStyle.Drag &&
                     (Elapsed >= tuning.DragTellSeconds + tuning.DragSeconds || DragTravelled >= tuning.DragMeters))
            {
                Phase = GrabPhase.Flung;
            }
            else if (Elapsed >= tuning.MaxSeconds)
            {
                Phase = GrabPhase.KnockedDown;
            }

            return cost;
        }

        /// <summary>The runtime reports how far the pair has really moved while dragging.</summary>
        public void Travelled(float meters)
        {
            if (!float.IsNaN(meters) && meters > 0f)
            {
                DragTravelled += meters;
            }
        }

        /// <summary>Nowhere to drag to (the next room is this one, or its spikes are up): throw at once.</summary>
        public void CancelDrag()
        {
            if (Phase == GrabPhase.Holding)
            {
                Phase = GrabPhase.Flung;
            }
        }

        /// <summary>A teammate's shove: progress up to the cap (the held player's own push finishes it) and a loosened grip.</summary>
        public void Shove(float progressBonus)
        {
            if (Phase != GrabPhase.Holding || float.IsNaN(progressBonus) || progressBonus <= 0f)
            {
                return;
            }

            if (Progress < tuning.ShoveProgressCap)
            {
                Progress = Math.Min(tuning.ShoveProgressCap, Progress + progressBonus);
            }

            shoveTimer = tuning.ShoveGripSeconds;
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
