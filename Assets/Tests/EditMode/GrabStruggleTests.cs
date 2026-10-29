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

        private static GrabStruggle Make(GrabStyle style) => new GrabStruggle(525f, new GrabTuning(), style);

        private static float MinGripOverTwoRhythms(GrabStruggle s)
        {
            float min = float.MaxValue;
            while (s.Elapsed < 1.8f && s.Phase == GrabPhase.Holding)
            {
                s.Step(Input(new Planar(0f, 0f), dt: 0.01f));
                min = System.Math.Min(min, s.Grip);
            }

            return min;
        }

        [Test]
        public void APinGripNeverDropsBelowHalf()
        {
            var s = Make(GrabStyle.Pin);
            Assert.GreaterOrEqual(MinGripOverTwoRhythms(s), 0.5f * 525f - 1e-3f);
            Assert.IsFalse(s.BoreDown);
        }

        [Test]
        public void AMixedGripBearsDownWithoutProgress()
        {
            var s = Make(GrabStyle.Mixed);
            while (s.Elapsed < 1.3f)
            {
                s.Step(Input(new Planar(0f, 0f), dt: 0.01f));
            }

            Assert.IsTrue(s.BoreDown);
            float min = float.MaxValue;
            while (s.Phase == GrabPhase.Holding)
            {
                s.Step(Input(new Planar(0f, 0f), dt: 0.01f));
                min = System.Math.Min(min, s.Grip);
            }

            Assert.GreaterOrEqual(min, 0.5f * 525f - 1e-3f);
        }

        [Test]
        public void AMixedGripStaysLooseWithProgress()
        {
            var s = Make(GrabStyle.Mixed);
            s.Shove(0.5f);
            while (s.Elapsed < 1.3f && s.Phase == GrabPhase.Holding)
            {
                s.Step(Input(new Planar(0f, 0f), dt: 0.01f));
            }

            Assert.IsFalse(s.BoreDown);
            Assert.AreEqual(GrabStyle.Mixed, s.Style);
        }

        [Test]
        public void PinAndBoreDownKnockDownWithSlam()
        {
            var pin = Make(GrabStyle.Pin);
            Assert.AreEqual(DamageTier.Slam, pin.KnockdownTier);

            var mixed = Make(GrabStyle.Mixed);
            Assert.AreEqual(DamageTier.Tackle, mixed.KnockdownTier);
            while (mixed.Phase == GrabPhase.Holding)
            {
                mixed.Step(Input(new Planar(0f, 0f)));
            }

            Assert.AreEqual(DamageTier.Slam, mixed.KnockdownTier);
        }

        [Test]
        public void ADragTellsThenDragsThenFlings()
        {
            var s = Make(GrabStyle.Drag);
            while (s.Elapsed < 0.2f) s.Step(Input(new Planar(0f, 0f), dt: 0.01f));
            Assert.IsTrue(s.IsDragTell);
            Assert.IsFalse(s.IsDragging);
            while (s.Elapsed < 0.8f) s.Step(Input(new Planar(0f, 0f), dt: 0.01f));
            Assert.IsTrue(s.IsDragTell, "the tell lasts a full second");
            while (s.Elapsed < 1.2f) s.Step(Input(new Planar(0f, 0f), dt: 0.01f));
            Assert.IsTrue(s.IsDragging);
            Assert.IsFalse(s.IsDragTell);
            while (s.Phase == GrabPhase.Holding) s.Step(Input(new Planar(0f, 0f), dt: 0.01f));
            Assert.AreEqual(GrabPhase.Flung, s.Phase);
            Assert.AreEqual(2.5f, s.Elapsed, 0.02f);
        }

        [Test]
        public void ADragEndsAfterThreeMeters()
        {
            var s = Make(GrabStyle.Drag);
            while (s.Elapsed < 1.5f) s.Step(Input(new Planar(0f, 0f), dt: 0.01f));
            Assert.AreEqual(GrabPhase.Holding, s.Phase);
            s.Travelled(3f);
            s.Step(Input(new Planar(0f, 0f), dt: 0.01f));
            Assert.AreEqual(GrabPhase.Flung, s.Phase);
        }

        [Test]
        public void CancelDragFlings()
        {
            var s = Make(GrabStyle.Drag);
            s.Step(Input(new Planar(0f, 0f), dt: 0.01f));
            s.CancelDrag();
            Assert.AreEqual(GrabPhase.Flung, s.Phase);
        }

        [Test]
        public void EscapeBeatsTheDrag()
        {
            var s = Make(GrabStyle.Drag);
            while (s.Phase == GrabPhase.Holding)
            {
                s.Step(Input(Away, true));
            }

            Assert.AreEqual(GrabPhase.Escaped, s.Phase);
        }

        [Test]
        public void ShovesAloneNeverFree()
        {
            var s = Make();
            for (int i = 0; i < 10; i++)
            {
                s.Shove(0.9f);
            }

            Assert.AreEqual(0.95f, s.Progress, 1e-5f);
            Assert.AreEqual(GrabPhase.Holding, s.Phase);
            s.Step(Input(new Planar(0f, 0f), dt: 0.01f));
            Assert.AreEqual(GrabPhase.Holding, s.Phase);
        }

        [Test]
        public void AShoveLoosensTheGripForASecond()
        {
            var plain = Make();
            var shoved = Make();
            shoved.Shove(0.1f);
            Assert.AreEqual(plain.Grip * 0.5f, shoved.Grip, 1e-2f);
            for (int i = 0; i < 110; i++)
            {
                plain.Step(Input(new Planar(0f, 0f), dt: 0.01f));
                shoved.Step(Input(new Planar(0f, 0f), dt: 0.01f));
            }

            Assert.AreEqual(plain.Grip, shoved.Grip, 1e-2f);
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

        /// <summary>Playtest 2026-10-29: nobody could get free. A rested player pushing the right way must manage it, even without sprint.</summary>
        [Test]
        public void ARestedPlayerWalkingAwayEscapesAStandardOni()
        {
            var tuning = new GrabTuning();
            var s = new GrabStruggle(tuning.FullGrip(BodySpec.Oni().DriveForce), tuning);
            while (s.Phase == GrabPhase.Holding)
            {
                s.Step(Input(Away, force: BodySpec.Player().DriveForce));
            }

            Assert.AreEqual(GrabPhase.Escaped, s.Phase);
        }

        [Test]
        public void ASpentPlayerWalkingIsKnockedDown()
        {
            var tuning = new GrabTuning();
            var s = new GrabStruggle(tuning.FullGrip(BodySpec.Oni().DriveForce), tuning);
            while (s.Phase == GrabPhase.Holding)
            {
                s.Step(Input(Away, force: Effort.DriveForce(BodySpec.Player().DriveForce, 0f)));
            }

            Assert.AreEqual(GrabPhase.KnockedDown, s.Phase);
        }

        [Test]
        public void ASpentPlayerSprintingAwayStillEscapes()
        {
            var tuning = new GrabTuning();
            var s = new GrabStruggle(tuning.FullGrip(BodySpec.Oni().DriveForce), tuning);
            while (s.Phase == GrabPhase.Holding)
            {
                s.Step(Input(Away, true, Effort.DriveForce(BodySpec.Player().DriveForce, 0.2f)));
            }

            Assert.AreEqual(GrabPhase.Escaped, s.Phase);
        }

        [Test]
        public void ProgressRateIsZeroWhenPushingTowardTheOni()
        {
            var s = Make();
            s.Step(Input(new Planar(0f, -1f), true));
            Assert.AreEqual(0f, s.ProgressRate);
            for (int i = 0; i < 30; i++)
            {
                s.Step(Input(Away, true));
            }

            Assert.Greater(s.ProgressRate, 0f);
        }

        /// <summary>Playtest 2026-10-29: the user asked for more escapes on Standard than on Harsh, as difficulty data.</summary>
        [Test]
        public void AnEasierDifficultyBuildsProgressFaster()
        {
            var tuning = new GrabTuning();
            var plain = new GrabStruggle(525f, tuning, GrabStyle.Mixed, 1f);
            var easy = new GrabStruggle(525f, tuning, GrabStyle.Mixed, 1.5f);
            for (int i = 0; i < 20; i++)
            {
                plain.Step(Input(Away, true));
                easy.Step(Input(Away, true));
            }

            Assert.AreEqual(plain.Progress * 1.5f, easy.Progress, 1e-3f);
        }

        [Test]
        public void StandardGrabsAreEasierThanHarsh()
        {
            Assert.Greater(DifficultyCatalog.Standard.GrabEase, DifficultyCatalog.Harsh.GrabEase);
            Assert.Greater(DifficultyCatalog.Harsh.GrabEase, 1f);
        }
    }
}
