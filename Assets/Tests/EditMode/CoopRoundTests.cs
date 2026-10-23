using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class CoopRoundTests
    {
        [Test]
        public void StartsWithEveryoneAliveAndNothingDecided()
        {
            CoopRound round = new CoopRound(2);
            Assert.AreEqual(PlayerStatus.Alive, round.StatusOf(0));
            Assert.AreEqual(PlayerStatus.Alive, round.StatusOf(1));
            Assert.AreEqual(2, round.AliveCount);
            Assert.IsFalse(round.IsOver);
            Assert.AreEqual(CoopOutcome.InProgress, round.Outcome);
        }

        [Test]
        public void BothEscapingIsPerfect()
        {
            CoopRound round = new CoopRound(2);
            round.MarkEscaped(0);
            Assert.IsFalse(round.IsOver, "the other player is still in the maze");
            round.MarkEscaped(1);
            Assert.IsTrue(round.IsOver);
            Assert.AreEqual(CoopOutcome.Perfect, round.Outcome);
        }

        [Test]
        public void OneEscapeAndOneOutIsASuccessInEitherOrder()
        {
            CoopRound a = new CoopRound(2);
            a.MarkEscaped(0);
            a.MarkOut(1);
            Assert.AreEqual(CoopOutcome.Success, a.Outcome);

            CoopRound b = new CoopRound(2);
            b.MarkOut(1);
            b.MarkEscaped(0);
            Assert.AreEqual(CoopOutcome.Success, b.Outcome);
        }

        [Test]
        public void BothOutIsAFailure()
        {
            CoopRound round = new CoopRound(2);
            round.MarkOut(0);
            round.MarkOut(1);
            Assert.IsTrue(round.IsOver);
            Assert.AreEqual(CoopOutcome.Failed, round.Outcome);
        }

        [Test]
        public void ASurvivorKeepsTheRoundGoingAfterTheOtherIsOut()
        {
            CoopRound round = new CoopRound(2);
            round.MarkOut(0);
            Assert.IsFalse(round.IsOver);
            Assert.AreEqual(1, round.AliveCount);
            Assert.AreEqual(CoopOutcome.InProgress, round.Outcome);
        }

        [Test]
        public void OnlyALivingPlayerCanBeMarked()
        {
            CoopRound round = new CoopRound(2);
            round.MarkOut(0);
            round.MarkEscaped(0);
            Assert.AreEqual(PlayerStatus.Out, round.StatusOf(0), "an out player cannot then escape");

            round.MarkEscaped(1);
            round.MarkOut(1);
            Assert.AreEqual(PlayerStatus.Escaped, round.StatusOf(1), "an escaped player cannot then be caught");
        }

        [Test]
        public void SinglePlayerEscapeIsASuccessAndBeingCaughtIsAFailure()
        {
            CoopRound escaped = new CoopRound(1);
            escaped.MarkEscaped(0);
            Assert.AreEqual(CoopOutcome.Success, escaped.Outcome);

            CoopRound caught = new CoopRound(1);
            caught.MarkOut(0);
            Assert.AreEqual(CoopOutcome.Failed, caught.Outcome);
        }

        [Test]
        public void UnknownPlayerIdsAreRejected()
        {
            CoopRound round = new CoopRound(2);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => round.MarkOut(2));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => round.StatusOf(-1));
        }
    }
}
