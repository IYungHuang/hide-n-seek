using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class ProgressionTests
    {
        [Test]
        public void FloorStateDerivesDeterministicallyFromSeed()
        {
            ulong seed = 123456789UL;
            FloorState f1a = new FloorState(1, seed);
            FloorState f1b = new FloorState(1, seed);
            FloorState f2 = new FloorState(2, seed);

            Assert.AreEqual(f1a.FloorSeed, f1b.FloorSeed);
            Assert.AreNotEqual(f1a.FloorSeed, f2.FloorSeed);
            Assert.AreEqual(4, f1a.GridWidth);
            Assert.AreEqual(4, f1a.GridHeight);
            Assert.AreEqual(2, f1a.OniCount);
            Assert.AreEqual(9.0f, f1a.SpikeSafeSeconds);

            // Floor 2
            Assert.AreEqual(2, f2.OniCount);
            Assert.Less(f2.SpikeSafeSeconds, f1a.SpikeSafeSeconds);

            // High floors
            FloorState f6 = new FloorState(6, seed);
            Assert.AreEqual(5, f6.GridWidth);
            Assert.AreEqual(5, f6.GridHeight);
            Assert.AreEqual(3, f6.OniCount);
            Assert.Greater(f6.OniSpeedMultiplier, 1.1f);
        }

        [Test]
        public void RunStateAdvancesFloorAndMaintainsRecord()
        {
            ulong seed = 987654321UL;
            RunState run = new RunState(seed);

            Assert.AreEqual(1, run.CurrentFloor);
            Assert.AreEqual(1, run.HighestFloor);
            Assert.AreEqual(0, run.EscapesCount);
            Assert.IsFalse(run.InCardDraft);

            IRandom rng = new SeededRandom(seed);
            run.TriggerFloorClear(rng);

            Assert.IsTrue(run.InCardDraft);
            Assert.AreEqual(3, run.CurrentDraft.Count);
            Assert.AreEqual(1, run.EscapesCount);

            // Select first card
            CardDefinition chosen = run.CurrentDraft[0];
            run.SelectDraftCard(0);

            Assert.IsFalse(run.InCardDraft);
            Assert.AreEqual(2, run.CurrentFloor);
            Assert.AreEqual(2, run.HighestFloor);
            Assert.Contains(chosen, run.ActiveCards);

            // Defeat
            run.MarkDefeat();
            Assert.IsTrue(run.IsRunOver);

            // Reset
            run.Reset(55555UL);
            Assert.AreEqual(1, run.CurrentFloor);
            Assert.AreEqual(2, run.HighestFloor, "Highest floor survives within session");
            Assert.IsFalse(run.IsRunOver);
            Assert.AreEqual(0, run.ActiveCards.Count);
        }

        [Test]
        public void CardDraftProvidesDistinctOptions()
        {
            IRandom rng = new SeededRandom(42UL);
            List<CardDefinition> cards = CardDraft.Deal(rng, 3);

            Assert.AreEqual(3, cards.Count);
            Assert.AreNotEqual(cards[0].Id, cards[1].Id);
            Assert.AreNotEqual(cards[1].Id, cards[2].Id);
            Assert.AreNotEqual(cards[0].Id, cards[2].Id);
        }

        [Test]
        public void PlayerInventoryManagesSlotCorrectly()
        {
            PlayerInventory inv = new PlayerInventory();
            Assert.IsFalse(inv.HasItem);
            Assert.AreEqual(PickupType.None, inv.Slot);

            Assert.IsTrue(inv.TryEquip(PickupType.MedicalInjector));
            Assert.IsTrue(inv.HasItem);
            Assert.AreEqual(PickupType.MedicalInjector, inv.Slot);

            PickupType used = inv.Use();
            Assert.AreEqual(PickupType.MedicalInjector, used);
            Assert.IsFalse(inv.HasItem);
            Assert.AreEqual(PickupType.None, inv.Slot);
        }
    }
}
