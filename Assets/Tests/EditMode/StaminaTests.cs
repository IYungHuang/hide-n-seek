using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class StaminaTests
    {
        private readonly StatModifiers none = new StatModifiers();

        private static void Run(Stamina stamina, Gait gait, float seconds, StatModifiers mods)
        {
            for (float t = 0f; t < seconds - 0.0001f; t += 0.1f)
            {
                stamina.Tick(0.1f, gait, mods);
            }
        }

        [Test]
        public void RunningDrainsSlowlyAndSprintingFast()
        {
            Stamina run = new Stamina(new StaminaTuning());
            Run(run, Gait.Run, 4f, none);
            Assert.AreEqual(80f, run.Current, 0.01f);

            Stamina sprint = new Stamina(new StaminaTuning());
            Run(sprint, Gait.Sprint, 2f, none);
            Assert.AreEqual(60f, sprint.Current, 0.01f);
        }

        [Test]
        public void SprintEmptiesInAboutFiveSecondsAndClampsAtZero()
        {
            Stamina stamina = new Stamina(new StaminaTuning());
            Run(stamina, Gait.Sprint, 6f, none);
            Assert.AreEqual(0f, stamina.Current, 0.001f);
            Assert.IsFalse(stamina.CanSprint);
        }

        [Test]
        public void IdleRecoversFasterThanWalking()
        {
            Stamina idle = new Stamina(new StaminaTuning());
            Run(idle, Gait.Sprint, 5f, none);
            Run(idle, Gait.Idle, 2f, none);

            Stamina walk = new Stamina(new StaminaTuning());
            Run(walk, Gait.Sprint, 5f, none);
            Run(walk, Gait.Walk, 2f, none);

            Assert.AreEqual(30f, idle.Current, 0.01f);
            Assert.AreEqual(16f, walk.Current, 0.01f);
        }

        [Test]
        public void RecoveryNeverExceedsMax()
        {
            Stamina stamina = new Stamina(new StaminaTuning());
            Run(stamina, Gait.Idle, 5f, none);
            Assert.AreEqual(100f, stamina.Current, 0.001f);
        }

        [Test]
        public void InjurySlowsRecoveryButNotDrain()
        {
            StatModifiers injured = new StatModifiers();
            Injuries.Apply(injured, "spikes");

            Stamina stamina = new Stamina(new StaminaTuning());
            Run(stamina, Gait.Sprint, 5f, injured);
            Run(stamina, Gait.Idle, 2f, injured);
            Assert.AreEqual(24f, stamina.Current, 0.01f, "15/s x 0.8 x 2 s");

            Stamina drain = new Stamina(new StaminaTuning());
            Run(drain, Gait.Run, 4f, injured);
            Assert.AreEqual(80f, drain.Current, 0.01f);
        }

        [Test]
        public void EffortIsFullAtFullStaminaAndNoneWhenEmpty()
        {
            Stamina stamina = new Stamina(new StaminaTuning());
            Assert.AreEqual(1f, stamina.Effort, 0.001f);

            Run(stamina, Gait.Sprint, 6f, none);
            Assert.AreEqual(0f, stamina.Effort, 0.001f);
        }

        [Test]
        public void EffortIsMonotonicAndStaysHighLonger()
        {
            Stamina stamina = new Stamina(new StaminaTuning());
            float previous = 2f;
            for (int i = 0; i < 100; i++)
            {
                float effort = stamina.Effort;
                Assert.LessOrEqual(effort, previous + 1e-5f);
                previous = effort;
                stamina.Tick(0.1f, Gait.Sprint, none);
            }

            Stamina half = new Stamina(new StaminaTuning());
            Run(half, Gait.Sprint, 2.5f, none);
            Assert.AreEqual(50f, half.Current, 0.01f);
            Assert.Greater(half.Effort, 0.5f, "log curve beats a straight line at half stamina");
        }

        [Test]
        public void WalkingIgnoresEffortSoItIsTheWayToRecover()
        {
            Stamina stamina = new Stamina(new StaminaTuning());
            Run(stamina, Gait.Sprint, 6f, none);
            Assert.AreEqual(2.8f, Effort.TopSpeed(2.8f, 2.8f, stamina.Effort));
        }

        [Test]
        public void JumpCostsStaminaAndNeedsSomeLeft()
        {
            Stamina stamina = new Stamina(new StaminaTuning());
            Assert.IsTrue(stamina.TrySpendJump());
            Assert.AreEqual(85f, stamina.Current, 0.001f);

            Run(stamina, Gait.Sprint, 6f, none);
            Assert.IsFalse(stamina.TrySpendJump());
            Assert.AreEqual(0f, stamina.Current);
        }

        [Test]
        public void ResetRestoresFullStamina()
        {
            Stamina stamina = new Stamina(new StaminaTuning());
            Run(stamina, Gait.Sprint, 4f, none);
            stamina.Reset();
            Assert.AreEqual(100f, stamina.Current);
        }

        [Test]
        public void CrouchedMovingResolvesToCrouch()
        {
            Assert.AreEqual(Gait.Crouch, GaitRules.Resolve(true, false, true, true, true));
            Assert.AreEqual(Gait.Idle, GaitRules.Resolve(false, false, false, true, true));
            Assert.AreEqual(Gait.Sprint, GaitRules.Resolve(true, false, true, true, false));
        }

        [Test]
        public void CrouchRegensLikeWalk()
        {
            Stamina walk = new Stamina(new StaminaTuning());
            Stamina crouch = new Stamina(new StaminaTuning());
            Run(walk, Gait.Sprint, 2f, none);
            Run(crouch, Gait.Sprint, 2f, none);
            Run(walk, Gait.Walk, 1f, none);
            Run(crouch, Gait.Crouch, 1f, none);
            Assert.AreEqual(walk.Current, crouch.Current, 1e-4f);
        }

        [Test]
        public void SlideCostsTwenty()
        {
            Stamina stamina = new Stamina(new StaminaTuning());
            Assert.IsTrue(stamina.TrySpendSlide());
            Assert.AreEqual(80f, stamina.Current, 1e-4f);
        }

        [Test]
        public void SlideRefusedWhenEmpty()
        {
            Stamina stamina = new Stamina(new StaminaTuning());
            Run(stamina, Gait.Sprint, 10f, none);
            Assert.AreEqual(0f, stamina.Current, 1e-4f);
            Assert.IsFalse(stamina.TrySpendSlide());
        }
    }

    public class GaitRulesTests
    {
        [Test]
        public void NoMovementIsIdle()
        {
            Assert.AreEqual(Gait.Idle, GaitRules.Resolve(false, true, true, true));
        }

        [Test]
        public void WalkBeatsSprint()
        {
            Assert.AreEqual(Gait.Walk, GaitRules.Resolve(true, true, true, true));
        }

        [Test]
        public void SprintNeedsForwardInputAndStamina()
        {
            Assert.AreEqual(Gait.Sprint, GaitRules.Resolve(true, false, true, true));
            Assert.AreEqual(Gait.Run, GaitRules.Resolve(true, false, false, true));
            Assert.AreEqual(Gait.Run, GaitRules.Resolve(true, false, true, false), "empty stamina falls back to run");
        }

        [Test]
        public void MovingWithoutModifiersIsRun()
        {
            Assert.AreEqual(Gait.Run, GaitRules.Resolve(true, false, false, true));
        }
    }

    public class StatModifiersTests
    {
        [Test]
        public void MultipliersStackAndDefaultToOne()
        {
            StatModifiers mods = new StatModifiers();
            Assert.AreEqual(1f, mods.Multiplier(StatId.MoveSpeed));
            Injuries.Apply(mods, "spikes");
            Injuries.Apply(mods, "spikes");
            Assert.AreEqual(0.93f * 0.93f, mods.Multiplier(StatId.MoveSpeed), 1e-5f);
            Assert.AreEqual(0.8f * 0.8f, mods.Multiplier(StatId.StaminaRegen), 1e-5f);
        }

        [Test]
        public void InjuryCountsPairsAndCureRemovesThemByTag()
        {
            StatModifiers mods = new StatModifiers();
            Injuries.Apply(mods, "spikes");
            Injuries.Apply(mods, "spikes");
            mods.Add(new Modifier { Stat = StatId.MoveSpeed, Multiplier = 1.2f, Source = "potion", Tag = "Haste" });
            Assert.AreEqual(2, Injuries.Count(mods));

            Assert.AreEqual(4, mods.RemoveByTag(Injuries.Tag));
            Assert.AreEqual(0, Injuries.Count(mods));
            Assert.AreEqual(1.2f, mods.Multiplier(StatId.MoveSpeed), 1e-5f, "other modifiers survive a cure");
        }

        [Test]
        public void ClearRemovesEverything()
        {
            StatModifiers mods = new StatModifiers();
            Injuries.Apply(mods, "spikes");
            mods.Clear();
            Assert.AreEqual(0, mods.Count);
        }

    }
}
