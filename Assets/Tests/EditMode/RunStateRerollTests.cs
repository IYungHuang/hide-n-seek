using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class RunStateRerollTests
    {
        [Test]
        public void RerollingKeepsTheFloorAndTheCardsAndChangesTheSeed()
        {
            RunState run = new RunState(42UL);
            run.StartAtFloor(3);
            run.TriggerFloorClear(new SeededRandom(7UL));
            run.PickDraftCard(0);
            run.ConfirmPendingDraft();
            Assert.AreEqual(4, run.CurrentFloor);
            int cards = run.ActiveCards.Count;
            int escapes = run.EscapesCount;
            ulong before = run.CurrentFloorState.FloorSeed;

            run.RerollFloor(SeededRandom.Derive(run.MasterSeed, 99UL).NextUInt64());

            Assert.AreEqual(4, run.CurrentFloor);
            Assert.AreEqual(4, run.CurrentFloorState.FloorNumber);
            Assert.AreEqual(cards, run.ActiveCards.Count);
            Assert.AreEqual(escapes, run.EscapesCount);
            Assert.AreNotEqual(before, run.CurrentFloorState.FloorSeed);
            Assert.AreEqual(1, run.Rerolls);
            Assert.IsFalse(run.IsRunOver);
        }

        [Test]
        public void StartingAtAFloorOnlyWorksBeforePlayBegins()
        {
            RunState run = new RunState(1UL);
            Assert.IsTrue(run.StartAtFloor(5));
            Assert.AreEqual(5, run.CurrentFloor);
            Assert.AreEqual(5, run.CurrentFloorState.FloorNumber);
            run.Begin();
            Assert.IsFalse(run.StartAtFloor(2));
            Assert.AreEqual(5, run.CurrentFloor);
        }

        [Test]
        public void TheAbyssIsBelowEveryFloorAndAnOniComesBack()
        {
            Assert.Less(AbyssRules.FallY, -1f);
            Assert.AreEqual(10f, AbyssRules.OniRespawnSeconds);
        }
    }
}
