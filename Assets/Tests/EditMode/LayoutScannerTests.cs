using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class LayoutScannerTests
    {
        [Test]
        public void SpawnsLayoutScanner_StartsAtFloorSix()
        {
            for (int floor = 1; floor <= 5; floor++)
            {
                Assert.IsFalse(ReconfigRules.SpawnsLayoutScanner(floor), $"Floor {floor} should not spawn LayoutScanner");
                Assert.IsFalse(ReconfigRules.ShouldSpawnLayoutScanner(floor, false));
            }

            for (int floor = 6; floor <= 12; floor++)
            {
                Assert.IsTrue(ReconfigRules.SpawnsLayoutScanner(floor), $"Floor {floor} should spawn LayoutScanner");
                Assert.IsTrue(ReconfigRules.ShouldSpawnLayoutScanner(floor, false));
                Assert.IsFalse(ReconfigRules.ShouldSpawnLayoutScanner(floor, true), "Should not spawn duplicate when a player already carries it");
            }
        }

        [Test]
        public void LayoutScannerMetadata_IsPopulated()
        {
            Assert.IsTrue(TacticalItemInfo.IsLayoutScanner(PickupType.LayoutScanner));
            Assert.IsFalse(TacticalItemInfo.IsLayoutScanner(PickupType.TacticalFlashlight));
            Assert.AreEqual(CaptureItemEffect.None, TacticalItemInfo.CaptureEffect(PickupType.LayoutScanner));
            Assert.AreEqual("配置圖掃描器", TacticalItemInfo.GetName(PickupType.LayoutScanner));
            Assert.IsFalse(string.IsNullOrEmpty(TacticalItemInfo.GetDescription(PickupType.LayoutScanner)));
        }

        [Test]
        public void Inventory_EquipsCarriesAndClearsLayoutScanner()
        {
            PlayerInventory inv = new PlayerInventory { HasBackpack = true };
            Assert.IsTrue(inv.TryAutoStore(PickupType.LayoutScanner, out int slot));
            Assert.AreEqual(0, slot);
            Assert.AreEqual(PickupType.LayoutScanner, inv.Slot);
            Assert.AreEqual(0, inv.IndexOf(PickupType.LayoutScanner));

            // Abyss fall wipes all carried items including LayoutScanner
            inv.ClearAll();
            Assert.AreEqual(-1, inv.IndexOf(PickupType.LayoutScanner));
            Assert.IsFalse(inv.HasAnyItem);
        }
    }
}
