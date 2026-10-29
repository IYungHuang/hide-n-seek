using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    /// <summary>Rules behind the intermission room: perk pick and confirm, belt unlock, debrief grade, synergy preview.</summary>
    public class IntermissionTests
    {
        [Test]
        public void APickedPerkIsOnlyTakenOnConfirm()
        {
            RunState run = new RunState(42UL);
            run.TriggerFloorClear(new SeededRandom(42UL));
            Assert.IsFalse(run.HasPendingDraft);
            Assert.IsNull(run.ConfirmPendingDraft(), "no pick, no advance");
            Assert.AreEqual(1, run.CurrentFloor);

            Assert.IsTrue(run.PickDraftCard(2));
            Assert.IsTrue(run.PickDraftCard(1), "the pick can change");
            CardDefinition expected = run.CurrentDraft[1];
            Assert.AreEqual(1, run.CurrentFloor, "picking does not move on");

            CardDefinition taken = run.ConfirmPendingDraft();
            Assert.AreSame(expected, taken);
            Assert.Contains(expected, run.ActiveCards);
            Assert.AreEqual(2, run.CurrentFloor);
            Assert.IsFalse(run.InCardDraft);
            Assert.AreEqual(-1, run.PendingDraftIndex);
        }

        [Test]
        public void PicksOutsideTheDraftOrOutOfRangeAreIgnored()
        {
            RunState run = new RunState(7UL);
            Assert.IsFalse(run.PickDraftCard(0));
            run.TriggerFloorClear(new SeededRandom(7UL));
            Assert.IsFalse(run.PickDraftCard(-1));
            Assert.IsFalse(run.PickDraftCard(run.CurrentDraft.Count));
            Assert.IsFalse(run.HasPendingDraft);
        }

        [Test]
        public void CancellingTheDraftStaysOnTheFloor()
        {
            RunState run = new RunState(9UL);
            run.TriggerFloorClear(new SeededRandom(9UL));
            run.PickDraftCard(0);
            run.CancelDraft();
            Assert.IsFalse(run.InCardDraft);
            Assert.IsFalse(run.HasPendingDraft);
            Assert.AreEqual(1, run.CurrentFloor);
            Assert.AreEqual(0, run.ActiveCards.Count);
        }

        [Test]
        public void TheBeltIsUnlockedInTheFirstIntermission()
        {
            RunState run = new RunState(1UL);
            Assert.IsFalse(run.HasTacticalBackpack);
            run.TriggerFloorClear(new SeededRandom(1UL));
            Assert.AreEqual(1, run.CurrentFloor);
            Assert.IsTrue(run.HasTacticalBackpack, "reordering the 4 slots must already work after floor 1");
            run.Reset(2UL);
            Assert.IsFalse(run.HasTacticalBackpack, "a new run starts with hands only");
        }

        private static FloorStats Stats(float seconds, int chases, int spikes, int items)
        {
            FloorStats stats = new FloorStats();
            stats.Tick(seconds);
            for (int i = 0; i < chases; i++) stats.AddChase();
            for (int i = 0; i < spikes; i++) stats.AddSpikeHit();
            for (int i = 0; i < items; i++) stats.AddItem();
            return stats;
        }

        [Test]
        public void FloorStatsCountAndReset()
        {
            FloorStats stats = Stats(12.5f, 2, 1, 3);
            stats.Tick(-1f);
            Assert.AreEqual(12.5f, stats.Seconds, 1e-4f, "negative time is ignored");
            Assert.AreEqual(2, stats.Chases);
            Assert.AreEqual(1, stats.SpikeHits);
            Assert.AreEqual(3, stats.ItemsCollected);
            stats.Reset();
            Assert.AreEqual(0f, stats.Seconds);
            Assert.AreEqual(0, stats.Chases + stats.SpikeHits + stats.ItemsCollected);
        }

        [Test]
        public void ACleanFastClearIsAnS()
        {
            Assert.AreEqual(DebriefGrade.S, Debrief.Grade(Stats(60f, 0, 0, 0)));
            Assert.AreEqual(100f, Debrief.Score(Stats(60f, 0, 0, 5), null), "the score is capped at 100");
        }

        [Test]
        public void GradesFallAtTheirBoundaries()
        {
            DebriefTuning t = new DebriefTuning();
            // 100 - 15 = 85: exactly S.
            Assert.AreEqual(85f, Debrief.Score(Stats(60f, 0, 1, 0), t));
            Assert.AreEqual(DebriefGrade.S, Debrief.Grade(Stats(60f, 0, 1, 0), t));
            // 100 - 15 - 10 = 75: A.
            Assert.AreEqual(DebriefGrade.A, Debrief.Grade(Stats(60f, 1, 1, 0), t));
            // 100 - 40 = 60: exactly A.
            Assert.AreEqual(60f, Debrief.Score(Stats(60f, 4, 0, 0), t));
            Assert.AreEqual(DebriefGrade.A, Debrief.Grade(Stats(60f, 4, 0, 0), t));
            // One more chase: B.
            Assert.AreEqual(DebriefGrade.B, Debrief.Grade(Stats(60f, 5, 0, 0), t));
        }

        [Test]
        public void TimeOverParCostsPointsPerTenSeconds()
        {
            DebriefTuning t = new DebriefTuning();
            Assert.AreEqual(100f, Debrief.Score(Stats(t.ParSeconds + 9f, 0, 0, 0), t));
            Assert.AreEqual(96f, Debrief.Score(Stats(t.ParSeconds + 10f, 0, 0, 0), t));
            Assert.AreEqual(0f, Debrief.Score(Stats(10000f, 9, 9, 0), t), "never below zero");
        }

        [Test]
        public void ItemsAddALittleButAreCapped()
        {
            DebriefTuning t = new DebriefTuning();
            Assert.AreEqual(73f, Debrief.Score(Stats(60f, 3, 0, 1), t));
            Assert.AreEqual(82f, Debrief.Score(Stats(60f, 3, 0, 20), t));
        }

        [Test]
        public void SynergyFindsCardsOnTheSameStatAndMultipliesThem()
        {
            CardDefinition fast = new CardDefinition("A", "a", "", CardEffectKind.StatMultiplier, StatId.MoveSpeed, 1.1f);
            CardDefinition faster = new CardDefinition("B", "b", "", CardEffectKind.StatMultiplier, StatId.MoveSpeed, 1.2f);
            CardDefinition regen = new CardDefinition("C", "c", "", CardEffectKind.StatMultiplier, StatId.StaminaRegen, 1.5f);
            CardDefinition spikes = new CardDefinition("D", "d", "", CardEffectKind.SpikeSafeBonus, bonusValue: 3f);
            CardDefinition spikes2 = new CardDefinition("E", "e", "", CardEffectKind.SpikeSafeBonus, bonusValue: 2f);
            List<CardDefinition> active = new List<CardDefinition> { fast, regen, spikes };

            List<CardDefinition> overlap = CardSynergy.Overlapping(faster, active);
            Assert.AreEqual(1, overlap.Count);
            Assert.AreSame(fast, overlap[0]);
            Assert.AreEqual(1.32f, CardSynergy.CombinedMultiplier(faster, active, StatId.MoveSpeed), 1e-4f);
            Assert.AreEqual(1.5f, CardSynergy.CombinedMultiplier(faster, active, StatId.StaminaRegen), 1e-4f);

            Assert.AreSame(spikes, CardSynergy.Overlapping(spikes2, active)[0], "same non-stat effect");
            Assert.AreEqual(0, CardSynergy.Overlapping(regen, new List<CardDefinition> { fast }).Count);
            Assert.AreEqual(0, CardSynergy.Overlapping(null, active).Count);
        }
    }
}
