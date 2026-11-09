using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class ProgressionTests
    {
        [Test]
        public void TheFirstGrabIsRememberedUntilTheRunResets()
        {
            RunState run = new RunState(1UL);
            Assert.IsFalse(run.HasBeenGrabbed);
            run.MarkGrabbed();
            Assert.IsTrue(run.HasBeenGrabbed);
            run.Reset(2UL);
            Assert.IsFalse(run.HasBeenGrabbed);
        }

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
            Assert.AreEqual(20f, f1a.SpikeSafeSeconds, "each room allows 20 s (D-041; 16 s until 2026-11-09)");

            // Floor 2
            Assert.AreEqual(2, f2.OniCount);
            Assert.AreEqual(20f, f2.SpikeSafeSeconds, "on every floor");

            // High floors
            FloorState f6 = new FloorState(6, seed);
            Assert.AreEqual(20f, f6.SpikeSafeSeconds, "on every floor");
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

        [Test]
        public void PlayerInventoryFloorOneRestrictedToSingleSlot()
        {
            PlayerInventory inv = new PlayerInventory();
            Assert.IsFalse(inv.HasBackpack);
            Assert.AreEqual(1, inv.UnlockedSlots);

            // Cannot select slot 1..3
            Assert.IsFalse(inv.SelectSlot(1));
            Assert.IsFalse(inv.SelectSlot(2));
            Assert.AreEqual(0, inv.SelectedIndex);

            // Next / Prev wraps around 1 slot (stays at 0)
            inv.NextSlot();
            Assert.AreEqual(0, inv.SelectedIndex);
            inv.PrevSlot();
            Assert.AreEqual(0, inv.SelectedIndex);

            // Auto store fills slot 0, then rejects additional items (must swap)
            Assert.IsTrue(inv.TryAutoStore(PickupType.MedicalInjector, out int placed));
            Assert.AreEqual(0, placed);
            Assert.IsFalse(inv.TryAutoStore(PickupType.SmokeGrenade, out placed));
            Assert.AreEqual(-1, placed);

            // Swapping still works
            PickupType swapped = inv.SwapCurrent(PickupType.SmokeGrenade);
            Assert.AreEqual(PickupType.MedicalInjector, swapped);
            Assert.AreEqual(PickupType.SmokeGrenade, inv.Slot);
        }

        [Test]
        public void PlayerInventoryFourSlotsSelectionAndCycling()
        {
            PlayerInventory inv = new PlayerInventory();
            inv.HasBackpack = true;
            Assert.AreEqual(4, PlayerInventory.SlotCount);
            Assert.AreEqual(4, inv.UnlockedSlots);
            Assert.AreEqual(0, inv.SelectedIndex);

            inv.NextSlot();
            Assert.AreEqual(1, inv.SelectedIndex);
            inv.NextSlot();
            Assert.AreEqual(2, inv.SelectedIndex);
            inv.NextSlot();
            Assert.AreEqual(3, inv.SelectedIndex);
            inv.NextSlot();
            Assert.AreEqual(0, inv.SelectedIndex, "Should wrap around on NextSlot");

            inv.PrevSlot();
            Assert.AreEqual(3, inv.SelectedIndex, "Should wrap around to 3 on PrevSlot");

            Assert.IsTrue(inv.SelectSlot(2));
            Assert.AreEqual(2, inv.SelectedIndex);
            Assert.IsFalse(inv.SelectSlot(-1));
            Assert.IsFalse(inv.SelectSlot(4));
            Assert.AreEqual(2, inv.SelectedIndex, "Out-of-range SelectSlot should be rejected");
        }

        [Test]
        public void PlayerInventoryAutoStoreAndSwap()
        {
            PlayerInventory inv = new PlayerInventory();
            inv.HasBackpack = true;

            // Store into empty slot 0 (current)
            Assert.IsTrue(inv.TryAutoStore(PickupType.MedicalInjector, out int placed));
            Assert.AreEqual(0, placed);
            Assert.AreEqual(PickupType.MedicalInjector, inv.Slot);

            // Store next item; slot 0 full, goes to slot 1
            Assert.IsTrue(inv.TryAutoStore(PickupType.SmokeGrenade, out placed));
            Assert.AreEqual(1, placed);

            // Fill slots 2 and 3
            Assert.IsTrue(inv.TryAutoStore(PickupType.DoorJammer, out placed));
            Assert.AreEqual(2, placed);
            Assert.IsTrue(inv.TryAutoStore(PickupType.TacticalFlashlight, out placed));
            Assert.AreEqual(3, placed);

            // Now all 4 slots full
            Assert.IsFalse(inv.TryAutoStore(PickupType.DecoyBeacon, out placed));
            Assert.AreEqual(-1, placed);

            // Swap into currently selected slot (0)
            PickupType old = inv.SwapCurrent(PickupType.DecoyBeacon);
            Assert.AreEqual(PickupType.MedicalInjector, old);
            Assert.AreEqual(PickupType.DecoyBeacon, inv.Slot);
            Assert.AreEqual(PickupType.DecoyBeacon, inv.Slots[0]);
        }

        [Test]
        public void PlayerInventoryKeyPouchAndItemInfo()
        {
            PlayerInventory inv = new PlayerInventory();

            Assert.IsTrue(TacticalItemInfo.IsKeyItem(PickupType.BlueKeycard));
            Assert.IsTrue(TacticalItemInfo.IsKeyItem(PickupType.RedKeycard));
            Assert.IsTrue(TacticalItemInfo.IsKeyItem(PickupType.ManualCrank));
            Assert.IsTrue(TacticalItemInfo.IsKeyItem(PickupType.FuseCell));
            Assert.IsFalse(TacticalItemInfo.IsKeyItem(PickupType.SmokeGrenade));

            Assert.IsFalse(inv.HasKeyItem(PickupType.BlueKeycard));
            Assert.IsTrue(inv.AddKeyItem(PickupType.BlueKeycard));
            Assert.IsTrue(inv.HasKeyItem(PickupType.BlueKeycard));
            Assert.IsFalse(inv.AddKeyItem(PickupType.BlueKeycard), "Duplicate add returns false");

            Assert.IsTrue(inv.RemoveKeyItem(PickupType.BlueKeycard));
            Assert.IsFalse(inv.HasKeyItem(PickupType.BlueKeycard));
            Assert.IsFalse(inv.RemoveKeyItem(PickupType.BlueKeycard));
        }
    }
}
