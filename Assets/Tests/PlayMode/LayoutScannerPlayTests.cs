using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class LayoutScannerPlayTests : GrabArenaTests
    {
        [TearDown]
        public void ScannerTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            Time.timeScale = 1f;
        }

        private IEnumerator LoadFloor(int floor)
        {
            GrayboxBootstrap.StartFloor = floor;
            GrayboxBootstrap.SeedOverride = 42UL;
            yield return Load(1);
            game = GrayboxGame.Instance;
            game.Players[0].Pressure.SetSafeSeconds(100000f);
            foreach (OniController oni in Object.FindObjectsByType<OniController>(FindObjectsSortMode.None))
            {
                oni.gameObject.SetActive(false);
            }
        }

        private static int CountLayoutScanners()
        {
            int count = 0;
            foreach (PickupItem p in Object.FindObjectsByType<PickupItem>(FindObjectsSortMode.None))
            {
                if (p != null && p.Type == PickupType.LayoutScanner) count++;
            }
            return count;
        }

        [UnityTest]
        public IEnumerator FloorFive_DoesNotSpawnLayoutScanner()
        {
            yield return LoadFloor(5);
            Assert.AreEqual(0, CountLayoutScanners(), "Floor 5 has only 1 reconfiguration and must not spawn LayoutScanner");
        }

        [UnityTest]
        public IEnumerator FloorSix_SpawnsOneLayoutScanner_UnlessAlreadyCarried()
        {
            yield return LoadFloor(6);
            Assert.AreEqual(1, CountLayoutScanners(), "Floor 6 must spawn exactly 1 LayoutScanner when player does not carry one");

            // Equip LayoutScanner on the player and rebuild Floor 6; no duplicate should spawn
            game.Players[0].Inventory.HasBackpack = true;
            game.Players[0].Inventory.TryAutoStore(PickupType.LayoutScanner, out _);
            GrayboxBootstrap bootstrap = Object.FindFirstObjectByType<GrayboxBootstrap>();
            bootstrap.RebuildFloor(new FloorState(6, 43UL), false);
            yield return null;

            Assert.AreEqual(0, CountLayoutScanners(), "Floor 6 must not spawn a duplicate LayoutScanner when player already carries one");
        }

        [UnityTest]
        public IEnumerator UsingLayoutScanner_TogglesTrueLayoutView_WithoutConsumingItem()
        {
            yield return LoadFloor(6);

            PlayerRig rig = game.Players[0];
            rig.Inventory.HasBackpack = true;
            rig.Inventory.TryAutoStore(PickupType.LayoutScanner, out _);

            Assert.IsFalse(game.IsLayoutScanOpen);
            Assert.IsFalse(game.Preview.Camera.enabled);

            Assert.IsTrue(game.ToggleLayoutScan(rig));
            Assert.IsTrue(game.IsLayoutScanOpen);
            Assert.IsTrue(game.Preview.Camera.enabled);
            Assert.IsTrue(game.IsSimulationRunning, "Layout scan must keep simulation running");
            Assert.AreEqual(PickupType.LayoutScanner, rig.Inventory.Slot, "LayoutScanner must not be consumed on use");

            Assert.IsTrue(game.ToggleLayoutScan(rig));
            Assert.IsFalse(game.IsLayoutScanOpen);
            Assert.IsFalse(game.Preview.Camera.enabled);
        }
    }
}
