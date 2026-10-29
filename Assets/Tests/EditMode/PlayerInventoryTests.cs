using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class PlayerInventoryTests
    {
        private static PlayerInventory Belt()
        {
            PlayerInventory inv = new PlayerInventory { HasBackpack = true };
            inv.Slots[0] = PickupType.SmokeGrenade;
            inv.Slots[1] = PickupType.LockpickKit;
            inv.Slots[2] = PickupType.None;
            inv.Slots[3] = PickupType.MedicalInjector;
            return inv;
        }

        [Test]
        public void SwapSlotsExchangesTwoSlots()
        {
            PlayerInventory inv = Belt();
            Assert.IsTrue(inv.SwapSlots(0, 1));
            Assert.AreEqual(PickupType.LockpickKit, inv.Slots[0], "the lockpick kit moves to slot 1 for a fast draw");
            Assert.AreEqual(PickupType.SmokeGrenade, inv.Slots[1]);

            Assert.IsTrue(inv.SwapSlots(3, 2), "an empty slot can take part");
            Assert.AreEqual(PickupType.None, inv.Slots[3]);
            Assert.AreEqual(PickupType.MedicalInjector, inv.Slots[2]);
        }

        [Test]
        public void SwappingTwiceRestoresTheOrder()
        {
            PlayerInventory inv = Belt();
            inv.SwapSlots(1, 3);
            inv.SwapSlots(3, 1);
            Assert.AreEqual(PickupType.LockpickKit, inv.Slots[1]);
            Assert.AreEqual(PickupType.MedicalInjector, inv.Slots[3]);
        }

        [Test]
        public void SwapSlotsRejectsBadAndLockedSlots()
        {
            PlayerInventory inv = Belt();
            Assert.IsFalse(inv.SwapSlots(0, 0));
            Assert.IsFalse(inv.SwapSlots(-1, 2));
            Assert.IsFalse(inv.SwapSlots(1, 4));

            inv.HasBackpack = false;
            Assert.IsFalse(inv.SwapSlots(0, 1), "without the belt only the hands slot is open");
            Assert.AreEqual(PickupType.SmokeGrenade, inv.Slots[0]);
            Assert.AreEqual(PickupType.LockpickKit, inv.Slots[1]);
        }

        [Test]
        public void TheSelectionStaysOnItsSlotIndex()
        {
            PlayerInventory inv = Belt();
            inv.SelectSlot(0);
            inv.SwapSlots(0, 1);
            Assert.AreEqual(0, inv.SelectedIndex);
            Assert.AreEqual(PickupType.LockpickKit, inv.Slot, "what is in hands is now what moved into slot 1");
        }

        [Test]
        public void ConsumeTakesTheFirstMatchingItem()
        {
            PlayerInventory inv = Belt();
            Assert.AreEqual(3, inv.IndexOf(PickupType.MedicalInjector));
            Assert.IsTrue(inv.Consume(PickupType.MedicalInjector));
            Assert.AreEqual(PickupType.None, inv.Slots[3]);
            Assert.AreEqual(-1, inv.IndexOf(PickupType.MedicalInjector));
            Assert.IsFalse(inv.Consume(PickupType.MedicalInjector));
            Assert.IsFalse(inv.Consume(PickupType.None));
        }
    }
}
