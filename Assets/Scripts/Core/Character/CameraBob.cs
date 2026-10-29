using System;

namespace HideNSeek.Core
{
    /// <summary>Numbers for the first-person head motion. Look only: no rule reads it (D-039).</summary>
    public sealed class CameraBobTuning
    {
        // Breathing while standing still; winded is when stamina is under WindedRatio.
        public float BreathHz = 0.25f;
        public float BreathMeters = 0.012f;
        public float WindedBreathHz = 0.75f;
        public float WindedBreathMeters = 0.025f;
        public float WindedRollDegrees = 0.4f;
        public float WindedRatio = 0.35f;

        // Figure-8 stride: x = ax cos(2 pi f t), y = ay sin(4 pi f t).
        public float WalkSpeed = 2.8f;
        public float SprintSpeed = 7.2f;
        public float WalkStrideHz = 1.8f;
        public float WalkSwayMeters = 0.02f;
        public float WalkBobMeters = 0.015f;
        public float SprintStrideHz = 2.8f;
        public float SprintSwayMeters = 0.045f;
        public float SprintBobMeters = 0.035f;
        public float CrouchScale = 0.5f;

        /// <summary>Extra dip when a sprinting foot lands: kicks in over StepDipSeconds, fades with StepDipDecay per second.</summary>
        public float StepDipMeters = 0.012f;
        public float StepDipDecay = 18f;
        public float StepDipSeconds = 0.03f;

        // Rolling into a strafe and the neck lagging behind a fast turn.
        public float StrafeRollPerMetrePerSecond = 0.8f;
        public float MaxStrafeRollDegrees = 2.5f;
        public float YawLagSeconds = 0.05f;
        public float MaxYawLagDegrees = 1.5f;

        // Slide: nose dips a little and the head shakes (the drop in height is the posture's, not this).
        public float SlidePitchDegrees = 1.5f;
        public float SlideShakeDegrees = 0.6f;
        public float SlideShakeHz = 14f;

        /// <summary>Time constant every weight eases with, so starting, stopping and switching gaits never jump.</summary>
        public float BlendSeconds = 0.12f;
    }

    public struct CameraBobInput
    {
        public float DeltaTime;

        /// <summary>Planar speed of the body (m/s).</summary>
        public float Speed;

        /// <summary>Planar velocity along the body's right (m/s); positive is moving right.</summary>
        public float Lateral;

        /// <summary>How fast the body turns (degrees per second; positive is to the right).</summary>
        public float YawRate;

        /// <summary>Stamina 0..1.</summary>
        public float StaminaRatio;

        public bool Grounded;
        public bool Sliding;
        public bool Crouched;
    }

    /// <summary>Head offset from the body's camera pose: metres (x right, y up) and degrees.</summary>
    public struct CameraBobPose
    {
        public float X;
        public float Y;
        public float Pitch;
        public float Yaw;
        public float Roll;
    }

    /// <summary>
    /// Procedural first-person head motion: breathing at rest (faster and deeper when winded), a figure-8 stride that
    /// speeds up and widens toward a sprint with a dip on each sprinting footfall, a roll into strafes, a short neck lag
    /// on fast turns and a shake while sliding. Every weight is eased, so the pose is continuous frame to frame.
    /// </summary>
    public sealed class CameraBob
    {
        private const float TwoPi = (float)(Math.PI * 2.0);

        private readonly CameraBobTuning tuning;
        private float stridePhase;
        private float breathPhase;
        private float slidePhase;
        private float strideWeight;
        private float sprintWeight;
        private float windedWeight;
        private float slideWeight;
        private float roll;
        private float yawLag;
        private float stepDip;
        private float stepKick;

        public CameraBob(CameraBobTuning tuning = null)
        {
            this.tuning = tuning ?? new CameraBobTuning();
        }

        public CameraBobTuning Tuning => tuning;

        public CameraBobPose Pose { get; private set; }

        /// <summary>0 standing still, 1 at full stride weight (walk speed or above).</summary>
        public float StrideWeight => strideWeight;

        public float WindedWeight => windedWeight;

        /// <summary>Footfalls counted so far (each adds a dip once sprinting).</summary>
        public int Footfalls { get; private set; }

        public void Reset()
        {
            stridePhase = 0f;
            breathPhase = 0f;
            slidePhase = 0f;
            strideWeight = 0f;
            sprintWeight = 0f;
            windedWeight = 0f;
            slideWeight = 0f;
            roll = 0f;
            yawLag = 0f;
            stepDip = 0f;
            stepKick = 0f;
            Footfalls = 0;
            Pose = default;
        }

        public CameraBobPose Step(in CameraBobInput input)
        {
            float dt = input.DeltaTime;
            if (!(dt > 0f) || float.IsInfinity(dt))
            {
                return Pose;
            }

            dt = Math.Min(dt, 0.1f);
            float blend = tuning.BlendSeconds > 0f ? 1f - (float)Math.Exp(-dt / tuning.BlendSeconds) : 1f;
            float speed = Finite(input.Speed);

            // Gait weights.
            bool striding = input.Grounded && !input.Sliding;
            float strideTarget = striding && tuning.WalkSpeed > 0f ? Clamp01(speed / tuning.WalkSpeed) : 0f;
            float span = tuning.SprintSpeed - tuning.WalkSpeed;
            float sprintTarget = striding && span > 0f ? Clamp01((speed - tuning.WalkSpeed) / span) : 0f;
            float windedTarget = tuning.WindedRatio > 0f ? 1f - Clamp01(Finite(input.StaminaRatio) / tuning.WindedRatio) : 0f;
            strideWeight += (strideTarget - strideWeight) * blend;
            sprintWeight += (sprintTarget - sprintWeight) * blend;
            windedWeight += (windedTarget - windedWeight) * blend;
            slideWeight += ((input.Sliding ? 1f : 0f) - slideWeight) * blend;

            // Stride: the phase only moves with the feet, so stopping fades the sway out where it is.
            float strideHz = Lerp(tuning.WalkStrideHz, tuning.SprintStrideHz, sprintWeight);
            float before = stridePhase;
            stridePhase += dt * strideHz * Math.Max(strideWeight, strideTarget > 0f ? 0.25f : 0f);
            if (CrossedFootfall(before, stridePhase))
            {
                Footfalls++;
                stepKick += tuning.StepDipMeters * sprintWeight;
            }

            stridePhase -= (float)Math.Floor(stridePhase);
            // The dip follows a decaying kick over a few frames: a jolt, not a one-frame jump.
            stepKick *= (float)Math.Exp(-tuning.StepDipDecay * dt);
            float dipBlend = tuning.StepDipSeconds > 0f ? 1f - (float)Math.Exp(-dt / tuning.StepDipSeconds) : 1f;
            stepDip += (stepKick - stepDip) * dipBlend;

            float crouch = input.Crouched ? tuning.CrouchScale : 1f;
            float swayAmp = Lerp(tuning.WalkSwayMeters, tuning.SprintSwayMeters, sprintWeight) * strideWeight * crouch;
            float bobAmp = Lerp(tuning.WalkBobMeters, tuning.SprintBobMeters, sprintWeight) * strideWeight * crouch;
            float x = swayAmp * (float)Math.Cos(TwoPi * stridePhase);
            float y = bobAmp * (float)Math.Sin(2f * TwoPi * stridePhase) - stepDip;

            // Breathing: the rate eases with how winded, through the phase, so it never skips.
            float breathHz = Lerp(tuning.BreathHz, tuning.WindedBreathHz, windedWeight);
            float breathAmp = Lerp(tuning.BreathMeters, tuning.WindedBreathMeters, windedWeight) * (1f - 0.5f * strideWeight);
            breathPhase += dt * breathHz;
            breathPhase -= (float)Math.Floor(breathPhase);
            float breath = (float)Math.Sin(TwoPi * breathPhase);
            y += breathAmp * breath;
            float breathRoll = tuning.WindedRollDegrees * windedWeight * (float)Math.Sin(Math.PI * breathPhase * 2.0 + 0.5);

            // Strafe roll and neck lag.
            float rollTarget = Clamp(-Finite(input.Lateral) * tuning.StrafeRollPerMetrePerSecond,
                -tuning.MaxStrafeRollDegrees, tuning.MaxStrafeRollDegrees);
            roll += (rollTarget - roll) * blend;
            float lagTarget = Clamp(-Finite(input.YawRate) * tuning.YawLagSeconds, -tuning.MaxYawLagDegrees, tuning.MaxYawLagDegrees);
            yawLag += (lagTarget - yawLag) * blend;

            // Slide shake.
            slidePhase += dt * tuning.SlideShakeHz;
            slidePhase -= (float)Math.Floor(slidePhase);
            float pitch = slideWeight * (tuning.SlidePitchDegrees + tuning.SlideShakeDegrees * (float)Math.Sin(TwoPi * slidePhase));

            Pose = new CameraBobPose
            {
                X = x,
                Y = y,
                Pitch = pitch,
                Yaw = yawLag,
                Roll = roll + breathRoll
            };
            return Pose;
        }

        /// <summary>A foot lands where the figure-8 is lowest: phase 0.375 and 0.875 of each stride.</summary>
        private static bool CrossedFootfall(float from, float to)
        {
            return Crossed(from, to, 0.375f) || Crossed(from, to, 0.875f) || Crossed(from, to, 1.375f);
        }

        private static bool Crossed(float from, float to, float mark) => from < mark && to >= mark;

        private static float Finite(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;

        private static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
