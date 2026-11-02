using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// What the heavy oni's locomotion clips carry, and the rules that follow from the body's real motion (D-061, D-062): the
    /// legs play what the body does, mixed by the angle of its travel against its facing, and its sight follows the way it moves
    /// while it steps sideways. Speeds are the ground speed of each clip at model scale 1 (m/s), measured by
    /// <c>HideNSeek.EditorTools.OniLocomotionMeasure</c> (menu Hide-N-Seek > Measure Oni Locomotion Speeds;
    /// <c>OniLocomotionTests</c> fail when a clip changes and these are not copied again). A model scaled by s moves its
    /// feet s times as fast, so a view divides the body's velocity by its scale before it reads them.
    /// <para>
    /// The mix (<see cref="Mix"/>): with theta the angle between the planar velocity and the facing, the forward gait (idle, walk,
    /// run) takes the share cos^2 theta and the side step (right or left by the sign of the sideways part) takes sin^2 theta.
    /// Inside a gait the body's speed sets the amplitude against idle: a = speed / that gait's measured natural speed, up to 1
    /// (the forward gait goes idle to walk to run along its speeds). No constant is tuned: the shares are the geometry and the
    /// natural speeds are measured. A body that goes slightly diagonally therefore still walks, heading a little off.
    /// </para>
    /// </summary>
    public static class OniLocomotion
    {
        /// <summary>The walk's hips travel over one cycle divided by its length (it read 1.649 before the clips were reimported with the current import settings; Unity's own root motion of the clip then read 1.62).</summary>
        public const float WalkSpeed = 1.655f;

        /// <summary>The run's, likewise (root motion: 3.36).</summary>
        public const float RunSpeed = 3.383f;

        /// <summary>The side step's. It is authored in place, so it is read from the stance feet sliding back under the hips (see <c>OniLocomotionMeasure</c>). The narrowed clip (ankles 0.26 of the Mixamo original from their hips) moves the ground at 0.134 m/s; the reading depends on the stance band (1 to 3 cm: 0.115 to 0.144) and on the foot (left 0.123, right 0.145), so it carries about +-0.015.</summary>
        public const float SideStepSpeed = 0.134f;

        public const string WeightIdle = "WIdle";
        public const string WeightWalk = "WWalk";
        public const string WeightRun = "WRun";
        public const string WeightSideRight = "WSideRight";
        public const string WeightSideLeft = "WSideLeft";

        public const string IdleClip = "HeavyOni_Idle";
        public const string WalkClip = "HeavyOni_Walk";
        public const string RunClip = "HeavyOni_Run";
        public const string SideStepRightClip = "HeavyOni_SideStep";
        public const string SideStepLeftClip = "HeavyOni_SideStepLeft";

        /// <summary>A clip and the velocity (right, forward) of the body it was authored for, in m/s at scale 1.</summary>
        public readonly struct ClipVelocity
        {
            public readonly string Clip;
            public readonly float Right;
            public readonly float Forward;
            /// <summary>The Animator float that is this clip's weight in the direct blend tree.</summary>
            public readonly string Parameter;

            public ClipVelocity(string clip, float right, float forward, string parameter)
            {
                Clip = clip;
                Right = right;
                Forward = forward;
                Parameter = parameter;
            }
        }

        /// <summary>The clips of the direct blend, one per weight.</summary>
        public static readonly ClipVelocity[] Clips =
        {
            new ClipVelocity(IdleClip, 0f, 0f, WeightIdle),
            new ClipVelocity(WalkClip, 0f, WalkSpeed, WeightWalk),
            new ClipVelocity(RunClip, 0f, RunSpeed, WeightRun),
            new ClipVelocity(SideStepRightClip, SideStepSpeed, 0f, WeightSideRight),
            new ClipVelocity(SideStepLeftClip, -SideStepSpeed, 0f, WeightSideLeft),
        };

        /// <summary>The velocity of the clip called <paramref name="clip"/>; false for a name that is not in the blend.</summary>
        public static bool TryVelocityOf(string clip, out float right, out float forward)
        {
            for (int i = 0; i < Clips.Length; i++)
            {
                if (Clips[i].Clip == clip)
                {
                    right = Clips[i].Right;
                    forward = Clips[i].Forward;
                    return true;
                }
            }

            right = 0f;
            forward = 0f;
            return false;
        }

        /// <summary>The weight of every clip (they add up to 1).</summary>
        public readonly struct Weights
        {
            public readonly float Idle, Walk, Run, SideRight, SideLeft;

            public Weights(float idle, float walk, float run, float sideRight, float sideLeft)
            {
                Idle = idle;
                Walk = walk;
                Run = run;
                SideRight = sideRight;
                SideLeft = sideLeft;
            }

            public float Sum => Idle + Walk + Run + SideRight + SideLeft;

            /// <summary>The ground velocity (right, forward) the clips add up to, at scale 1.</summary>
            public (float Right, float Forward) Velocity => ((SideRight - SideLeft) * SideStepSpeed, Walk * WalkSpeed + Run * RunSpeed);
        }

        /// <summary>The share of the travel that is the forward gait, cos^2 theta (theta = the angle between velocity and facing). Moving backwards (forward below 0) it is still cos^2: there is no backward clip. Exactly still: 1 (all idle anyway).</summary>
        public static float ForwardShare(float right, float forward)
        {
            double r2 = (double)right * right;
            double f2 = (double)forward * forward;
            return r2 + f2 <= 0.0 ? 1f : (float)(f2 / (r2 + f2));
        }

        /// <summary>The share of the travel that is the side step, sin^2 theta.</summary>
        public static float SideShare(float right, float forward)
        {
            double r2 = (double)right * right;
            double f2 = (double)forward * forward;
            return r2 + f2 <= 0.0 ? 0f : (float)(r2 / (r2 + f2));
        }

        /// <summary>
        /// The clips' weights for a body moving at (<paramref name="right"/>, <paramref name="forward"/>) m/s at scale 1 in its own
        /// frame: the forward gait takes cos^2 theta (idle, walk or run, or a walk-run mix by the speed), the side step sin^2 theta
        /// (right or left by the sign of the sideways part), and in each the speed against the gait's natural speed (capped at 1)
        /// is the amplitude against idle.
        /// </summary>
        public static Weights Mix(float right, float forward)
        {
            double speed = Math.Sqrt((double)right * right + (double)forward * forward);
            if (speed <= 0.0)
            {
                return new Weights(1f, 0f, 0f, 0f, 0f);
            }

            double side = SideShare(right, forward);
            double fwd = 1.0 - side;

            // The forward gait: idle -> walk by speed / walk, then walk -> run between the two natural speeds.
            double walk, run;
            if (speed <= WalkSpeed)
            {
                walk = speed / WalkSpeed;
                run = 0.0;
            }
            else if (speed < RunSpeed)
            {
                run = (speed - WalkSpeed) / (RunSpeed - WalkSpeed);
                walk = 1.0 - run;
            }
            else
            {
                walk = 0.0;
                run = 1.0;
            }

            double forwardIdle = speed <= WalkSpeed ? 1.0 - walk : 0.0;
            double sideAmplitude = Math.Min(1.0, speed / SideStepSpeed);
            double sideIdle = 1.0 - sideAmplitude;
            double sideRight = right > 0f ? side * sideAmplitude : 0.0;
            double sideLeft = right < 0f ? side * sideAmplitude : 0.0;
            double idle = fwd * forwardIdle + side * sideIdle;
            return new Weights((float)idle, (float)(fwd * walk), (float)(fwd * run), (float)sideRight, (float)sideLeft);
        }

        /// <summary>
        /// The one playback rate of the locomotion state that keeps the feet on the floor: the body's speed over the speed the mix
        /// itself carries (<see cref="Weights.Velocity"/>), never below 1. Inside the clips' speeds the carried speed is the body's
        /// (rate 1 when going straight ahead); where a gait is asked for more than its natural speed (past the run, or a side step
        /// faster than 0.134 m/s) the same clips play faster by that ratio, so the cadence scales and the feet stay locked in
        /// magnitude. It is one rate for the whole state (an Animator state has one speed multiplier), so a mix of a forward gait
        /// and a side step cannot lock both directions at once.
        /// </summary>
        public static float PlaybackRate(float bodyRight, float bodyForward)
        {
            double body = Math.Sqrt((double)bodyRight * bodyRight + (double)bodyForward * bodyForward);
            var carried = Mix(bodyRight, bodyForward).Velocity;
            double blend = Math.Sqrt((double)carried.Right * carried.Right + (double)carried.Forward * carried.Forward);
            if (blend <= 0.0)
            {
                return 1f;
            }

            return (float)Math.Max(1.0, body / blend);
        }

        /// <summary>
        /// Whether the side step has a larger share than the forward gait (sin^2 theta > cos^2 theta, theta above 45 degrees): then
        /// the body is side-stepping and looks the way it goes. Exactly still is not side-stepping; moving backwards straight is not.
        /// </summary>
        public static bool IsSideStepping(float right, float forward)
        {
            return SideShare(right, forward) > ForwardShare(right, forward);
        }
    }
}
