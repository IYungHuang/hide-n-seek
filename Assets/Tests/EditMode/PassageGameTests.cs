using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class PassageGameTests
    {
        private static PassageGame Game(out PassageHabits habits)
        {
            habits = new PassageHabits();
            return new PassageGame(new PassageTuning());
        }

        private static float FlankShare(PassageHabits habits, PassageGame game, ulong seed)
        {
            SeededRandom random = new SeededRandom(seed);
            int flanks = 0;
            const int draws = 2000;
            for (int i = 0; i < draws; i++)
            {
                if (game.Begin(0, 0, 0, AllySeen.None, habits, random) == PassagePlan.Flank)
                {
                    flanks++;
                }

                game.Clear();
            }

            return flanks / (float)draws;
        }

        [Test]
        public void NoHabitsIsAboutEven()
        {
            PassageGame game = Game(out PassageHabits habits);
            Assert.That(FlankShare(habits, game, 1), Is.InRange(0.45f, 0.55f));
        }

        [Test]
        public void GoingThroughMakesFlankingLikelier()
        {
            PassageGame game = Game(out PassageHabits habits);
            for (int i = 0; i < 6; i++)
            {
                habits.Record(0, true);
            }

            Assert.AreEqual(7.0 / 8.0, habits.FlankChance(0), 1e-9);
            Assert.Greater(FlankShare(habits, game, 2), 0.8f);
        }

        [Test]
        public void ReversingMakesFollowingLikelier()
        {
            PassageGame game = Game(out PassageHabits habits);
            for (int i = 0; i < 6; i++)
            {
                habits.Record(0, false);
            }

            Assert.AreEqual(1.0 / 8.0, habits.FlankChance(0), 1e-9);
            Assert.Less(FlankShare(habits, game, 3), 0.2f);
        }

        [Test]
        public void AllyInPassageMeansFlank()
        {
            PassageGame game = Game(out PassageHabits habits);
            SeededRandom random = new SeededRandom(4);
            for (int i = 0; i < 50; i++)
            {
                Assert.AreEqual(PassagePlan.Flank, game.Begin(0, 0, 0, AllySeen.InPassage, habits, random));
                game.Clear();
            }
        }

        [Test]
        public void AllyAtFarMouthMeansFollow()
        {
            PassageGame game = Game(out PassageHabits habits);
            SeededRandom random = new SeededRandom(5);
            for (int i = 0; i < 50; i++)
            {
                Assert.AreEqual(PassagePlan.Follow, game.Begin(0, 0, 0, AllySeen.AtFarMouth, habits, random));
                game.Clear();
            }
        }

        [Test]
        public void BeginWhileActiveKeepsThePlan()
        {
            PassageGame game = Game(out PassageHabits habits);
            Assert.AreEqual(PassagePlan.Flank, game.Begin(3, 1, 0, AllySeen.InPassage, habits, null));
            Assert.AreEqual(PassagePlan.Flank, game.Begin(0, 0, 1, AllySeen.AtFarMouth, habits, null));
            Assert.AreEqual(3, game.Passage, "the first passage is still the one in play");
            Assert.AreEqual(1, game.PlayerId);
            Assert.AreEqual(0, game.EntryMouth);
        }

        [Test]
        public void FlankTimesOutIntoFollow()
        {
            PassageGame game = Game(out PassageHabits habits);
            game.Begin(0, 0, 0, AllySeen.InPassage, habits, null);

            game.Tick(3.9f, true);
            Assert.AreEqual(PassagePlan.Flank, game.Plan, "still waiting");
            game.Tick(0.2f, true);
            Assert.AreEqual(PassagePlan.Follow, game.Plan, "four seconds is enough");
            Assert.AreEqual(1, game.EntryMouth, "it goes in from the far side now");
            Assert.AreEqual(0, game.FarMouth);
        }

        [Test]
        public void TicksAwayFromTheFarMouthDontCountAsWaiting()
        {
            PassageGame game = Game(out PassageHabits habits);
            game.Begin(0, 0, 0, AllySeen.InPassage, habits, null);

            game.Tick(1.5f, false);
            game.Tick(1.5f, false);
            Assert.AreEqual(PassagePlan.Flank, game.Plan);
            game.Tick(3.9f, true);
            Assert.AreEqual(PassagePlan.Flank, game.Plan, "only the time at the mouth counts");
            game.Tick(0.2f, true);
            Assert.AreEqual(PassagePlan.Follow, game.Plan);
        }

        [Test]
        public void AFlankThatCannotArriveStillGivesUp()
        {
            PassageGame game = Game(out PassageHabits habits);
            game.Begin(0, 0, 0, AllySeen.InPassage, habits, null);

            game.Tick(4.9f, false);
            Assert.AreEqual(PassagePlan.Flank, game.Plan);
            game.Tick(0.2f, false);
            Assert.AreEqual(PassagePlan.Follow, game.Plan, "it never idles at a blocked mouth");
        }

        [Test]
        public void SeenOutsideRecordsAndEnds()
        {
            PassageGame game = Game(out PassageHabits habits);
            game.Begin(0, 0, 0, AllySeen.InPassage, habits, null);
            game.SeenOutside(0, 1, habits);
            Assert.AreEqual(1, habits.Through(0), "out the far mouth is going through");
            Assert.AreEqual(PassagePlan.None, game.Plan);

            game.Clear();
            game.Begin(0, 0, 0, AllySeen.InPassage, habits, null);
            game.SeenOutside(0, 0, habits);
            Assert.AreEqual(1, habits.Reverse(0), "out the same mouth is turning back");

            game.Clear();
            game.Begin(0, 0, 0, AllySeen.InPassage, habits, null);
            game.SeenOutside(1, 1, habits);
            Assert.IsTrue(game.Active, "another player is not this game's evidence");
            Assert.AreEqual(0, habits.Through(1));
        }

        [Test]
        public void IntelResetClearsPassageHabits()
        {
            OniIntel intel = new OniIntel(new HoneycombLayout(4, 4), new BeliefTuning());
            intel.Passages.Record(0, true);
            Assert.AreEqual(1, intel.Passages.Through(0));

            intel.Reset();

            Assert.AreEqual(0, intel.Passages.Through(0));
            Assert.AreEqual(0, intel.Passages.Reverse(0));
        }
    }
}
