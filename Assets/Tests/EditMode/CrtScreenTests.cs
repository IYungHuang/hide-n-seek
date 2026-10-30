using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class CrtScreenTests
    {
        private const float Dt = 1f / 60f;

        private static CrtScreen Screen(CrtScreenTuning tuning = null)
        {
            CrtScreen.Enabled = true;
            return new CrtScreen(tuning);
        }

        /// <summary>Runs <paramref name="seconds"/> of frames and returns how long it took to leave the phase, or -1.</summary>
        private static float TickFor(CrtScreen screen, float seconds)
        {
            int frames = (int)(seconds / Dt);
            for (int i = 0; i < frames; i++)
            {
                screen.Tick(Dt);
            }

            return seconds;
        }

        [TearDown]
        public void RestoreEnabled()
        {
            CrtScreen.Enabled = true;
        }

        [Test]
        public void CurveWarmUpStartsAsALineAndEndsOnAWholePicture()
        {
            CrtPowerFrame start = CrtPowerCurve.WarmUp(0f, 0.45f, 0.35f);
            Assert.AreEqual(0f, start.Beam, 1e-5f, "no beam before the tube heats");
            Assert.AreEqual(1f, start.Collapse, 1e-5f, "starts as a single line");

            CrtPowerFrame end = CrtPowerCurve.WarmUp(0.45f, 0.45f, 0.35f);
            Assert.AreEqual(1f, end.Beam, 1e-5f);
            Assert.AreEqual(0f, end.Collapse, 1e-5f, "opened to the whole picture");
        }

        [Test]
        public void WarmUpFlaresPastFullBrightnessThenSettles()
        {
            CrtScreen screen = Screen();
            screen.WarmUp();

            float peak = 0f;
            for (int i = 0; i < 60; i++)
            {
                screen.Tick(Dt);
                peak = System.Math.Max(peak, screen.Frame.Beam);
            }

            Assert.Greater(peak, 1.2f, "a cold tube flares brighter than steady");
            Assert.LessOrEqual(peak, 1.36f, "but not by an absurd amount");
            Assert.AreEqual(CrtPowerPhase.On, screen.Phase);
            Assert.AreEqual(1f, screen.Frame.Beam, 1e-5f);
            Assert.AreEqual(0f, screen.Frame.Collapse, 1e-5f);
        }

        [Test]
        public void WarmUpWithDelayStaysDarkThenOpens()
        {
            CrtScreen screen = Screen();
            screen.WarmUp(0.1f);

            TickFor(screen, 0.05f);
            Assert.AreEqual(CrtPowerPhase.Off, screen.Phase, "still the dark beat");
            Assert.AreEqual(0f, screen.Frame.Beam, 1e-5f);

            TickFor(screen, 0.1f);
            Assert.AreEqual(CrtPowerPhase.WarmUp, screen.Phase, "beam opening");

            TickFor(screen, 0.6f);
            Assert.AreEqual(CrtPowerPhase.On, screen.Phase);
        }

        [Test]
        public void CollapseCancelsAPendingWarmUp()
        {
            CrtScreen screen = Screen();
            screen.WarmUp(0.1f);
            screen.BeginCollapse();

            TickFor(screen, 0.2f);
            Assert.AreNotEqual(CrtPowerPhase.WarmUp, screen.Phase);
            TickFor(screen, 1.0f);
            Assert.AreEqual(CrtPowerPhase.Off, screen.Phase, "went dark and stayed dark");
        }

        [Test]
        public void WarmUpNeverJumpsBetweenFrames()
        {
            CrtScreen screen = Screen();
            screen.WarmUp();
            float previous = screen.Frame.Beam;
            for (int i = 0; i < 60; i++)
            {
                screen.Tick(Dt);
                Assert.Less(System.Math.Abs(screen.Frame.Beam - previous), 0.2f, "no jump between frames");
                previous = screen.Frame.Beam;
            }
        }

        [Test]
        public void CollapseSqueezesToALineThenCoolsOff()
        {
            CrtScreen screen = Screen();
            screen.BeginCollapse();

            float glow = 0f;
            for (int i = 0; i < 60; i++)
            {
                screen.Tick(Dt);
                glow = System.Math.Max(glow, screen.Frame.Afterglow);
            }

            Assert.Greater(glow, 0f, "the phosphor glows after the beam stops");

            TickFor(screen, 1f);
            Assert.AreEqual(CrtPowerPhase.Off, screen.Phase);
            Assert.AreEqual(0f, screen.Frame.Beam, 1e-5f);
            Assert.AreEqual(1f, screen.Frame.Collapse, 1e-5f, "stays as a line");
            Assert.AreEqual(0f, screen.Frame.Afterglow, 1e-5f);
        }

        [Test]
        public void CollapsePassesThroughTheLineBeforeGoingDark()
        {
            CrtScreen screen = Screen();
            screen.BeginCollapse();

            float mostSqueezed = 0f;
            for (int i = 0; i < 30; i++)
            {
                screen.Tick(Dt);
                mostSqueezed = System.Math.Max(mostSqueezed, screen.Frame.Collapse);
            }

            Assert.AreEqual(1f, mostSqueezed, 0.05f);
        }

        [Test]
        public void SimplifiedShortensEveryTransition()
        {
            CrtScreen normal = Screen();
            CrtScreen simple = Screen();
            simple.Simplified = true;

            normal.WarmUp();
            simple.WarmUp();
            for (int i = 0; i < 15; i++)
            {
                normal.Tick(Dt);
                simple.Tick(Dt);
            }

            Assert.AreEqual(CrtPowerPhase.On, simple.Phase, "0.25 s is enough when simplified");
            Assert.AreEqual(CrtPowerPhase.WarmUp, normal.Phase, "the full warm-up is 0.45 s");
        }

        [Test]
        public void ReducedRemovesTheFlareAndHalvesTheRoll()
        {
            CrtScreen screen = Screen();
            screen.Reduced = true;
            screen.WarmUp();

            float peak = 0f;
            for (int i = 0; i < 90; i++)
            {
                screen.Tick(Dt);
                peak = System.Math.Max(peak, screen.Frame.Beam);
            }

            Assert.LessOrEqual(peak, 1f, "no cold flare");

            screen.SwitchIn();
            Assert.AreEqual(0.5f, screen.SyncLoss, 1e-5f, "the roll is gentler");
        }

        [Test]
        public void SwitchInLosesSyncThenLocksAgain()
        {
            CrtScreen screen = Screen();
            screen.SwitchIn();
            Assert.AreEqual(1f, screen.SyncLoss, 1e-5f);

            TickFor(screen, 0.5f);
            Assert.AreEqual(0f, screen.SyncLoss, 1e-5f);
        }

        [Test]
        public void SwitchInDoesNotTurnTheTubeOff()
        {
            CrtScreen screen = Screen();
            screen.SwitchIn();
            for (int i = 0; i < 30; i++)
            {
                screen.Tick(Dt);
                Assert.AreEqual(CrtPowerPhase.On, screen.Phase);
                Assert.AreEqual(1f, screen.Frame.Beam, 1e-5f);
            }
        }

        [Test]
        public void DisabledForcesASteadyPicture()
        {
            CrtScreen screen = Screen();
            screen.Reduced = true;
            screen.BeginCollapse();
            screen.Tick(Dt);

            CrtScreen.Enabled = false;
            screen.Tick(Dt);

            Assert.AreEqual(CrtPowerPhase.On, screen.Phase);
            Assert.AreEqual(1f, screen.Frame.Beam, 1e-5f);
            Assert.AreEqual(0f, screen.Frame.Collapse, 1e-5f);
            Assert.AreEqual(0f, screen.SyncLoss, 1e-5f);
        }

        [Test]
        public void ALongFrameCannotSkipAWholeTransition()
        {
            CrtScreen screen = Screen();
            screen.BeginCollapse();
            screen.Tick(10f);

            Assert.AreEqual(CrtPowerPhase.Collapse, screen.Phase, "a frozen frame may not skip the squeeze");
            Assert.LessOrEqual(screen.Frame.Collapse, 1f);
        }

        [Test]
        public void BadDeltaTimeHoldsTheFrame()
        {
            CrtScreen screen = Screen();
            screen.WarmUp();
            screen.Tick(Dt);
            CrtPowerFrame before = screen.Frame;

            screen.Tick(0f);
            screen.Tick(float.NaN);
            screen.Tick(float.PositiveInfinity);

            Assert.AreEqual(before.Beam, screen.Frame.Beam, 1e-5f);
            Assert.AreEqual(CrtPowerPhase.WarmUp, screen.Phase);
        }

        [Test]
        public void ZeroLengthTransitionsAreInstant()
        {
            CrtScreenTuning tuning = new CrtScreenTuning
            {
                WarmUpSeconds = 0f,
                CollapseSeconds = 0f,
                AfterglowSeconds = 0f
            };

            CrtScreen screen = Screen(tuning);
            screen.WarmUp();
            screen.Tick(Dt);
            Assert.AreEqual(CrtPowerPhase.On, screen.Phase, "a zero warm-up is on at once");

            screen.BeginCollapse();
            screen.Tick(Dt);
            Assert.AreEqual(CrtPowerPhase.Afterglow, screen.Phase, "straight to the glow");

            screen.Tick(Dt);
            Assert.AreEqual(CrtPowerPhase.Off, screen.Phase, "and then off");
        }

        [Test]
        public void ClearReturnsToASteadyPicture()
        {
            CrtScreen screen = Screen();
            screen.BeginCollapse();
            TickFor(screen, 0.2f);
            screen.SwitchIn();

            screen.Clear();

            Assert.AreEqual(CrtPowerPhase.On, screen.Phase);
            Assert.AreEqual(1f, screen.Frame.Beam, 1e-5f);
            Assert.AreEqual(0f, screen.SyncLoss, 1e-5f);
        }
    }
}
