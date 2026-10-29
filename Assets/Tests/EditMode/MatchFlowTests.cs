using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class MatchFlowTests
    {
        [Test]
        public void StartsAtTheModeSelect()
        {
            MatchFlow flow = new MatchFlow();
            Assert.AreEqual(MatchPhase.ModeSelect, flow.Phase);
        }

        [Test]
        public void ChoosingOneOrTwoPlayersOpensTheMapPreview()
        {
            MatchFlow one = new MatchFlow();
            one.SelectPlayers(1);
            Assert.AreEqual(MatchPhase.MapPreview, one.Phase);
            Assert.AreEqual(1, one.PlayerCount);

            MatchFlow two = new MatchFlow();
            two.SelectPlayers(2);
            Assert.AreEqual(2, two.PlayerCount);
        }

        [Test]
        public void OtherPlayerCountsAreIgnored()
        {
            MatchFlow flow = new MatchFlow();
            flow.SelectPlayers(3);
            Assert.AreEqual(MatchPhase.ModeSelect, flow.Phase);
            flow.SelectPlayers(0);
            Assert.AreEqual(MatchPhase.ModeSelect, flow.Phase);
        }

        [Test]
        public void TwoPlayersBothHaveToBeReady()
        {
            MatchFlow flow = new MatchFlow();
            flow.SelectPlayers(2);

            flow.SetReady(0, true);
            flow.Tick();
            Assert.AreEqual(MatchPhase.MapPreview, flow.Phase, "waiting for player 2");
            Assert.IsFalse(flow.AllReady);

            flow.SetReady(1, true);
            Assert.IsTrue(flow.AllReady);
            flow.Tick();
            Assert.AreEqual(MatchPhase.Playing, flow.Phase);
        }

        [Test]
        public void ASinglePlayerStartsAloneWhenReady()
        {
            MatchFlow flow = new MatchFlow();
            flow.SelectPlayers(1);
            flow.Tick();
            Assert.AreEqual(MatchPhase.MapPreview, flow.Phase);
            flow.SetReady(0, true);
            flow.Tick();
            Assert.AreEqual(MatchPhase.Playing, flow.Phase);
        }

        [Test]
        public void ReadinessCanBeTakenBack()
        {
            MatchFlow flow = new MatchFlow();
            flow.SelectPlayers(2);
            flow.SetReady(0, true);
            flow.SetReady(0, false);
            flow.SetReady(1, true);
            flow.Tick();
            Assert.AreEqual(MatchPhase.MapPreview, flow.Phase);
            Assert.IsFalse(flow.ReadyOf(0));
            Assert.IsTrue(flow.ReadyOf(1));
        }

        [Test]
        public void ReadinessOutsideThePreviewIsIgnored()
        {
            MatchFlow flow = new MatchFlow();
            flow.SetReady(0, true);
            flow.SelectPlayers(2);
            Assert.IsFalse(flow.ReadyOf(0), "a press on the mode screen does not carry over");
            flow.SetReady(5, true);
            Assert.IsFalse(flow.AllReady);
        }

        [Test]
        public void EndingMovesFromPlayingToOverAndRestartReturnsToThePreview()
        {
            MatchFlow flow = new MatchFlow();
            flow.SelectPlayers(2);
            flow.SetReady(0, true);
            flow.SetReady(1, true);
            flow.Tick();
            flow.End();
            Assert.AreEqual(MatchPhase.Over, flow.Phase);

            flow.Restart();
            Assert.AreEqual(MatchPhase.MapPreview, flow.Phase);
            Assert.AreEqual(2, flow.PlayerCount, "same number of players");
            Assert.IsFalse(flow.ReadyOf(0));
            Assert.IsFalse(flow.ReadyOf(1));
        }

        [Test]
        public void EndAndRestartOnlyWorkInTheirOwnPhases()
        {
            MatchFlow flow = new MatchFlow();
            flow.End();
            Assert.AreEqual(MatchPhase.ModeSelect, flow.Phase);
            flow.Restart();
            Assert.AreEqual(MatchPhase.ModeSelect, flow.Phase);
        }

        [Test]
        public void BackReturnsToTheModeSelectFromThePreviewAndTheResult()
        {
            MatchFlow flow = new MatchFlow();
            flow.SelectPlayers(2);
            flow.SetReady(0, true);
            flow.Back();
            Assert.AreEqual(MatchPhase.ModeSelect, flow.Phase);
            Assert.AreEqual(0, flow.PlayerCount);
            Assert.IsFalse(flow.ReadyOf(0));

            flow.SelectPlayers(1);
            flow.SetReady(0, true);
            flow.Tick();
            flow.End();
            flow.Back();
            Assert.AreEqual(MatchPhase.ModeSelect, flow.Phase);
        }

        [Test]
        public void BackDoesNothingWhilePlaying()
        {
            MatchFlow flow = new MatchFlow();
            flow.SelectPlayers(1);
            flow.SetReady(0, true);
            flow.Tick();
            flow.Back();
            Assert.AreEqual(MatchPhase.Playing, flow.Phase);
        }

        [Test]
        public void ResetToPreviewResetsPhaseAndReadinessFromAnyPhase()
        {
            MatchFlow flow = new MatchFlow();
            flow.SelectPlayers(2);
            flow.SetReady(0, true);
            flow.SetReady(1, true);
            flow.Tick();
            Assert.AreEqual(MatchPhase.Playing, flow.Phase);

            flow.ResetToPreview(2);
            Assert.AreEqual(MatchPhase.MapPreview, flow.Phase);
            Assert.IsFalse(flow.ReadyOf(0));
            Assert.IsFalse(flow.ReadyOf(1));
            Assert.IsFalse(flow.AllReady);
        }

        private static MatchFlow Playing(int players)
        {
            MatchFlow flow = new MatchFlow();
            flow.SelectPlayers(players);
            for (int i = 0; i < players; i++)
            {
                flow.SetReady(i, true);
            }

            flow.Tick();
            return flow;
        }

        [Test]
        public void ClearingAFloorOpensTheIntermissionAndLeavingItOpensTheNextPreview()
        {
            MatchFlow flow = Playing(2);
            flow.EnterIntermission();
            Assert.AreEqual(MatchPhase.Intermission, flow.Phase);

            flow.Tick();
            Assert.AreEqual(MatchPhase.Intermission, flow.Phase, "ticking does not leave by itself");

            flow.LeaveIntermission();
            Assert.AreEqual(MatchPhase.MapPreview, flow.Phase);
            Assert.AreEqual(2, flow.PlayerCount);
            Assert.IsFalse(flow.ReadyOf(0), "everyone readies up again for the new floor");
            Assert.IsFalse(flow.ReadyOf(1));

            flow.SetReady(0, true);
            flow.SetReady(1, true);
            flow.Tick();
            Assert.AreEqual(MatchPhase.Playing, flow.Phase, "and the loop goes round again");
            flow.EnterIntermission();
            Assert.AreEqual(MatchPhase.Intermission, flow.Phase);
        }

        [Test]
        public void TheIntermissionOnlyOpensFromPlay()
        {
            MatchFlow flow = new MatchFlow();
            flow.EnterIntermission();
            Assert.AreEqual(MatchPhase.ModeSelect, flow.Phase);

            flow.SelectPlayers(1);
            flow.EnterIntermission();
            Assert.AreEqual(MatchPhase.MapPreview, flow.Phase);

            flow.LeaveIntermission();
            Assert.AreEqual(MatchPhase.MapPreview, flow.Phase, "leaving is ignored outside the intermission");
        }

        [Test]
        public void TheIntermissionCannotBeEndedOrBackedOutOf()
        {
            MatchFlow flow = Playing(1);
            flow.EnterIntermission();
            flow.End();
            Assert.AreEqual(MatchPhase.Intermission, flow.Phase);
            flow.Back();
            Assert.AreEqual(MatchPhase.Intermission, flow.Phase);
            flow.Tick();
            Assert.AreEqual(MatchPhase.Intermission, flow.Phase, "old readiness does not start anything");
        }

        [Test]
        public void RestartFromTheIntermissionReplaysTheFloorPreview()
        {
            MatchFlow flow = Playing(1);
            flow.EnterIntermission();
            flow.Restart();
            Assert.AreEqual(MatchPhase.MapPreview, flow.Phase);
            Assert.IsFalse(flow.ReadyOf(0));
        }
    }
}
