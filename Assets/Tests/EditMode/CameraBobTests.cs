using System;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class CameraBobTests
    {
        private const float Dt = 1f / 60f;

        private static CameraBobInput Input(float speed, float stamina = 1f, float lateral = 0f, float yawRate = 0f,
            bool grounded = true, bool sliding = false, bool crouched = false)
        {
            return new CameraBobInput
            {
                DeltaTime = Dt,
                Speed = speed,
                Lateral = lateral,
                YawRate = yawRate,
                StaminaRatio = stamina,
                Grounded = grounded,
                Sliding = sliding,
                Crouched = crouched
            };
        }

        private struct Range
        {
            public float MinX, MaxX, MinY, MaxY, MaxStep;
            public CameraBobPose Last;
        }

        /// <summary>Runs <paramref name="seconds"/> (after a settling second) and records the extremes and the largest per-frame move.</summary>
        private static Range Run(CameraBob bob, CameraBobInput input, float seconds)
        {
            for (int i = 0; i < 60; i++)
            {
                bob.Step(input);
            }

            Range r = new Range { MinX = float.MaxValue, MaxX = float.MinValue, MinY = float.MaxValue, MaxY = float.MinValue };
            CameraBobPose prev = bob.Pose;
            int frames = (int)(seconds / Dt);
            for (int i = 0; i < frames; i++)
            {
                CameraBobPose p = bob.Step(input);
                AssertFinite(p);
                r.MinX = Math.Min(r.MinX, p.X);
                r.MaxX = Math.Max(r.MaxX, p.X);
                r.MinY = Math.Min(r.MinY, p.Y);
                r.MaxY = Math.Max(r.MaxY, p.Y);
                r.MaxStep = Math.Max(r.MaxStep, Math.Max(Math.Abs(p.X - prev.X), Math.Abs(p.Y - prev.Y)));
                prev = p;
            }

            r.Last = prev;
            return r;
        }

        private static void AssertFinite(CameraBobPose p)
        {
            foreach (float v in new[] { p.X, p.Y, p.Pitch, p.Yaw, p.Roll })
            {
                Assert.IsFalse(float.IsNaN(v) || float.IsInfinity(v), "pose must stay finite");
            }
        }

        [Test]
        public void StandingStillBreathesGently()
        {
            CameraBob bob = new CameraBob();
            Range r = Run(bob, Input(0f), 8f);
            CameraBobTuning t = bob.Tuning;
            Assert.AreEqual(0f, r.MaxX - r.MinX, 1e-5f, "no sideways sway at rest");
            Assert.AreEqual(t.BreathMeters * 2f, r.MaxY - r.MinY, 0.002f, "full breath swing");
            Assert.Less(r.MaxStep, 0.001f, "slow breath, tiny per-frame change");
        }

        [Test]
        public void WindedBreathingIsDeeperAndFaster()
        {
            CameraBob calm = new CameraBob();
            CameraBob winded = new CameraBob();
            Range c = Run(calm, Input(0f, 1f), 8f);
            Range w = Run(winded, Input(0f, 0f), 8f);
            Assert.Greater(w.MaxY - w.MinY, (c.MaxY - c.MinY) * 1.8f);
            Assert.Greater(w.MaxStep, c.MaxStep * 2f, "a faster rhythm moves more per frame");
            Assert.Greater(winded.WindedWeight, 0.99f);
            Assert.AreNotEqual(0f, w.Last.Roll, "winded breath rolls the head a little");
        }

        [Test]
        public void WalkingTracesAFigureEightWithinItsAmplitude()
        {
            CameraBob bob = new CameraBob();
            CameraBobTuning t = bob.Tuning;
            Range r = Run(bob, Input(t.WalkSpeed), 4f);
            float breath = t.BreathMeters * 0.5f;
            Assert.AreEqual(t.WalkSwayMeters, r.MaxX, 0.002f);
            Assert.AreEqual(-t.WalkSwayMeters, r.MinX, 0.002f);
            Assert.LessOrEqual(r.MaxY, t.WalkBobMeters + breath + 1e-4f);
            Assert.GreaterOrEqual(r.MinY, -(t.WalkBobMeters + breath + 1e-4f));
            Assert.Greater(r.MaxY - r.MinY, t.WalkBobMeters * 1.5f);
            Assert.Less(r.MaxStep, 0.01f, "no jumps");
        }

        [Test]
        public void SprintingSwingsWiderFasterAndDipsOnFootfalls()
        {
            CameraBob walk = new CameraBob();
            CameraBob sprint = new CameraBob();
            CameraBobTuning t = walk.Tuning;
            Range w = Run(walk, Input(t.WalkSpeed), 4f);
            int walkSteps = walk.Footfalls;
            Range s = Run(sprint, Input(t.SprintSpeed), 4f);

            Assert.Greater(s.MaxX - s.MinX, (w.MaxX - w.MinX) * 2f);
            Assert.Greater(s.MaxY - s.MinY, w.MaxY - w.MinY);
            Assert.Greater(sprint.Footfalls, walkSteps * 1.4f, "faster cadence");
            Assert.Less(s.MinY, -t.SprintBobMeters, "the footfall dip goes below the stride's low point");
            Assert.Less(s.MaxStep, 0.03f, "still continuous");
        }

        [Test]
        public void StartingAndStoppingNeverJump()
        {
            CameraBob bob = new CameraBob();
            CameraBobPose prev = bob.Pose;
            float maxStep = 0f;
            for (int i = 0; i < 600; i++)
            {
                float speed = (i / 60) % 2 == 0 ? 0f : bob.Tuning.SprintSpeed;
                CameraBobPose p = bob.Step(Input(speed, stamina: (i % 200) / 200f));
                AssertFinite(p);
                maxStep = Math.Max(maxStep, Math.Max(Math.Abs(p.X - prev.X), Math.Abs(p.Y - prev.Y)));
                prev = p;
            }

            Assert.Less(maxStep, 0.03f);
        }

        [Test]
        public void StrafingRollsAgainstTheMoveAndIsClamped()
        {
            CameraBob bob = new CameraBob();
            Range r = Run(bob, Input(2f, lateral: 2f), 1f);
            Assert.AreEqual(-1.6f, r.Last.Roll, 0.05f, "-v * 0.8 degrees");

            CameraBob fast = new CameraBob();
            Range f = Run(fast, Input(9f, lateral: -9f), 1f);
            Assert.AreEqual(fast.Tuning.MaxStrafeRollDegrees, f.Last.Roll, 0.05f);
        }

        [Test]
        public void FastTurnsLagTheNeckWithinTheClamp()
        {
            CameraBob bob = new CameraBob();
            Range r = Run(bob, Input(0f, yawRate: 20f), 1f);
            Assert.AreEqual(-1f, r.Last.Yaw, 0.02f, "20 deg/s * 0.05 s behind");

            CameraBob flick = new CameraBob();
            Range f = Run(flick, Input(0f, yawRate: 900f), 1f);
            Assert.AreEqual(-flick.Tuning.MaxYawLagDegrees, f.Last.Yaw, 0.01f);

            Range settle = Run(flick, Input(0f), 1f);
            Assert.AreEqual(0f, settle.Last.Yaw, 0.01f, "the head catches up once the turn stops");
        }

        [Test]
        public void SlidingDipsTheNoseAndShakesThenRecovers()
        {
            CameraBob bob = new CameraBob();
            CameraBobTuning t = bob.Tuning;
            float minPitch = float.MaxValue;
            float maxPitch = float.MinValue;
            for (int i = 0; i < 60; i++)
            {
                bob.Step(Input(6f, sliding: true));
            }

            for (int i = 0; i < 60; i++)
            {
                CameraBobPose p = bob.Step(Input(6f, sliding: true));
                minPitch = Math.Min(minPitch, p.Pitch);
                maxPitch = Math.Max(maxPitch, p.Pitch);
            }

            Assert.Greater(minPitch, 0f, "nose stays down");
            Assert.AreEqual(t.SlidePitchDegrees + t.SlideShakeDegrees, maxPitch, 0.1f);
            Assert.AreEqual(t.SlideShakeDegrees * 2f, maxPitch - minPitch, 0.15f);
            Assert.Less(bob.StrideWeight, 0.01f, "no stride while sliding");

            Range after = Run(bob, Input(0f), 1f);
            Assert.AreEqual(0f, after.Last.Pitch, 0.01f);
        }

        [Test]
        public void AirborneAndCrouchedSoftenTheStride()
        {
            CameraBob air = new CameraBob();
            Range a = Run(air, Input(4f, grounded: false), 2f);
            Assert.AreEqual(0f, a.MaxX - a.MinX, 1e-4f, "no stride in the air");

            CameraBob crouch = new CameraBob();
            Range c = Run(crouch, Input(crouch.Tuning.WalkSpeed, crouched: true), 4f);
            Assert.AreEqual(crouch.Tuning.WalkSwayMeters * crouch.Tuning.CrouchScale, c.MaxX, 0.002f);
        }

        [Test]
        public void BadInputIsIgnored()
        {
            CameraBob bob = new CameraBob();
            bob.Step(Input(2f));
            CameraBobPose before = bob.Pose;
            CameraBobInput zero = Input(2f);
            zero.DeltaTime = 0f;
            Assert.AreEqual(before.Y, bob.Step(zero).Y, "paused: pose holds");

            CameraBobInput nan = Input(float.NaN, float.NaN, float.NaN, float.PositiveInfinity);
            AssertFinite(bob.Step(nan));
            CameraBobInput nanDt = Input(2f);
            nanDt.DeltaTime = float.NaN;
            AssertFinite(bob.Step(nanDt));

            bob.Reset();
            Assert.AreEqual(0f, bob.Pose.Y);
            Assert.AreEqual(0, bob.Footfalls);
        }
    }
}
