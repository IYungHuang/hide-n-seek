using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class GrabStruggleTests
    {
        private static readonly Planar Away = new Planar(0f, 1f);

        private static StruggleInput Input(Planar push, bool sprint = false, float force = 420f, bool obstacle = false, float dt = 1f / 60f)
        {
            return new StruggleInput { DeltaTime = dt, Push = push, Sprint = sprint, PushForce = force, AwayFromOni = Away, OniAgainstObstacle = obstacle };
        }

        private static GrabStruggle Make() => new GrabStruggle(525f, new GrabTuning());

        [Test]
        public void TheGripBreathesBetweenTightAndLoose()
        {
            var s = Make();
            Assert.AreEqual(525f, s.Grip, 0.5f);
            Assert.IsFalse(s.IsLoose);
            while (s.Elapsed < 0.45f - 1e-4f)
            {
                s.Step(Input(new Planar(0f, 0f), dt: 0.05f));
            }

            Assert.AreEqual(0.45f, s.Elapsed, 1e-3f);
            Assert.AreEqual(210f, s.Grip, 1f);
            Assert.IsTrue(s.IsLoose);
        }

        [Test]
        public void PushingAwayAtTheLooseMomentEscapes()
        {
            var s = Make();
            while (s.Phase == GrabPhase.Holding)
            {
                s.Step(Input(Away, true));
            }

            Assert.AreEqual(GrabPhase.Escaped, s.Phase);
            Assert.Less(s.Elapsed, 2.5f);
        }

        [Test]
        public void PushingIntoTheOniOrSidewaysGainsNothing()
        {
            var s = Make();
            for (int i = 0; i < 100; i++)
            {
                s.Step(Input(new Planar(0f, -1f), true));
                s.Step(Input(new Planar(1f, 0f), true));
            }

            Assert.AreEqual(0f, s.Progress, 1e-6f);
        }

        [Test]
        public void DoingNothingEndsInAKnockdownAtTheCap()
        {
            var s = Make();
            for (int i = 0; i < 400 && s.Phase == GrabPhase.Holding; i++)
            {
                s.Step(Input(new Planar(0f, 0f)));
            }

            Assert.AreEqual(GrabPhase.KnockedDown, s.Phase);
            Assert.AreEqual(2.5f, s.Elapsed, 0.02f);
            Assert.AreEqual(0f, s.StaminaSpent);
            Assert.AreEqual(30f, s.RemainingMinimumCost, 1e-4f);
        }

        [Test]
        public void AWallBehindTheOniHalvesTheGrip()
        {
            var s = Make();
            s.Step(Input(new Planar(0f, 0f), obstacle: true, dt: 1e-4f));
            Assert.AreEqual(262.5f, s.Grip, 1f);
        }

        [Test]
        public void StrugglingCostsStaminaAndSprintCostsMore()
        {
            var a = new GrabStruggle(100000f, new GrabTuning { MaxSeconds = 5f });
            float spent = 0f;
            for (int i = 0; i < 60; i++)
            {
                spent += a.Step(Input(Away));
            }

            Assert.AreEqual(10f, spent, 0.2f);
            Assert.AreEqual(spent, a.StaminaSpent, 1e-3f);

            var b = new GrabStruggle(100000f, new GrabTuning { MaxSeconds = 5f });
            spent = 0f;
            for (int i = 0; i < 60; i++)
            {
                spent += b.Step(Input(Away, true));
            }

            Assert.AreEqual(35f, spent, 0.5f);
        }

        [Test]
        public void BreakFreeEscapesAtOnce()
        {
            var s = Make();
            s.BreakFree();
            Assert.AreEqual(GrabPhase.Escaped, s.Phase);
            float elapsed = s.Elapsed;
            Assert.AreEqual(0f, s.Step(Input(Away, true)));
            Assert.AreEqual(elapsed, s.Elapsed);
            Assert.AreEqual(GrabPhase.Escaped, s.Phase);
        }

        [Test]
        public void BadInputLeavesTheStateAlone()
        {
            var s = Make();
            Assert.AreEqual(0f, s.Step(Input(Away, dt: 0f)));
            Assert.AreEqual(0f, s.Step(Input(Away, dt: float.NaN)));
            Assert.AreEqual(0f, s.Elapsed);
            s.Step(Input(new Planar(0f, 0f)));
            Assert.IsFalse(float.IsNaN(s.Grip));
            Assert.IsFalse(float.IsNaN(s.Progress));
        }

        [Test]
        public void StaminaDrainRemovesAndClamps()
        {
            var pool = new Stamina(new StaminaTuning());
            Assert.AreEqual(30f, pool.Drain(30f), 1e-4f);
            Assert.AreEqual(70f, pool.Current, 1e-4f);
            Assert.AreEqual(70f, pool.Drain(500f), 1e-4f);
            Assert.AreEqual(0f, pool.Current);
            Assert.AreEqual(0f, pool.Drain(-5f));
        }
    }
}
