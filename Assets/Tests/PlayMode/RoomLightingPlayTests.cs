using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class RoomLightingPlayTests
    {
        private GrayboxGame game;
        private PlayerRig rig;
        private PlayerController player;
        private OniController oni;
        private RoomMap map;

        private IEnumerator Setup()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            game = Object.FindObjectOfType<GrayboxGame>();
            map = game.Map;

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            oni = onis[0];
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].gameObject.SetActive(false);
            }

            rig = game.Players[0];
            player = rig.Controller;
            rig.Health.MaxHealth = 999;
            rig.Health.ResetHealth();
            rig.Pressure.SetSafeSeconds(100000f);
            player.InputSource = new ScriptedPlayerInput();
            Time.captureFramerate = 60;
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.InteriorStructuresEnabled = false;
            GrayboxBootstrap.FloorSurfacesEnabled = false;
        }

        private Room PickTestRoom() => map.Get(new RoomId(1, 1));

        private void PlaceOni(Vector3 position, Vector3 facing)
        {
            oni.ResetOni();
            oni.transform.position = position + Vector3.up;
            oni.transform.rotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z), Vector3.up);
            Physics.SyncTransforms();
        }

        private void PlacePlayer(Vector3 position, Vector3 facing)
        {
            player.Teleport(position + Vector3.up * 0.1f);
            player.transform.rotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z), Vector3.up);
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator BlackoutHidesUnlitPlayerAtNineMetersAndFlashlightExposesThem()
        {
            yield return Setup();

            Room room = PickTestRoom();
            RoomLightingController ctrl = room.gameObject.AddComponent<RoomLightingController>();
            ctrl.Configure(RoomLightMode.Blackout, 1UL, null);

            oni.enabled = false;
            Vector3 c = room.Center;
            // 9.0 m apart across the hex room (> Standard Oni's ~7.04 m blackout vision range)
            PlaceOni(c + Vector3.back * 4.5f, Vector3.forward);
            PlacePlayer(c + Vector3.forward * 4.5f, Vector3.back);
            yield return null;

            Assert.IsFalse(oni.EvaluateSight(rig),
                "Unlit player 9 m away in a Blackout room must be hidden from Standard Oni.");

            rig.Inventory.Slot = PickupType.TacticalFlashlight;
            for (int f = 0; f < 30 && !rig.Flashlight.HandIsFree; f++)
            {
                yield return null;
            }
            rig.Flashlight.Toggle();
            yield return null;

            Assert.IsTrue(rig.Flashlight.IsShining, "Flashlight must be shining after Toggle.");
            Assert.IsTrue(oni.EvaluateSight(rig),
                "Turning on the flashlight in a Blackout room must expose the player to Oni sight.");
        }

        [UnityTest]
        public IEnumerator DarkRoomStrobeGrantsBonusStunDuration()
        {
            yield return Setup();

            Room normalRoom = map.Get(new RoomId(1, 1));
            Room darkRoom = map.Get(new RoomId(2, 1));
            darkRoom.gameObject.AddComponent<RoomLightingController>().Configure(RoomLightMode.Blackout, 2UL, null);

            // Normal room strobe
            PlaceOni(normalRoom.Center + Vector3.back * 2f, Vector3.forward);
            PlacePlayer(normalRoom.Center + Vector3.forward * 2f, Vector3.back);
            yield return null;

            rig.Inventory.Slot = PickupType.TacticalFlashlight;
            Assert.IsTrue(rig.Flashlight.TryStrobe());
            float normalStun = oni.StunTimer;

            // Dark room strobe
            rig.Flashlight.ResetCharges();
            PlaceOni(darkRoom.Center + Vector3.back * 2f, Vector3.forward);
            PlacePlayer(darkRoom.Center + Vector3.forward * 2f, Vector3.back);
            yield return null;

            Assert.IsTrue(rig.Flashlight.TryStrobe());
            float darkStun = oni.StunTimer;

            Assert.Greater(darkStun, normalStun * 1.15f,
                $"Dark room strobe stun ({darkStun:F2}s) must grant +20% bonus over normal room ({normalStun:F2}s).");
        }
    }
}
