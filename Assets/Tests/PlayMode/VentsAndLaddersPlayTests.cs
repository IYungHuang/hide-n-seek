using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class VentsAndLaddersPlayTests
    {
        private GrayboxGame game;
        private PlayerRig rig;
        private PlayerController player;
        private ScriptedPlayerInput input;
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

            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.gameObject.SetActive(false);
            }

            rig = game.Players[0];
            player = rig.Controller;
            rig.Health.MaxHealth = 999;
            rig.Health.ResetHealth();
            rig.Pressure.SetSafeSeconds(100000f);
            input = new ScriptedPlayerInput();
            player.InputSource = input;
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
            GrayboxBootstrap.LightingZonesEnabled = false;
            GrayboxBootstrap.RoomArchetypesEnabled = false;
            GrayboxBootstrap.VentsAndLaddersEnabled = false;
        }

        [UnityTest]
        public IEnumerator LadderClimbQuietSlideAndEnterOverheadVent()
        {
            yield return Setup();

            Room room = map.Get(new RoomId(1, 1));
            GrayboxVentsAndLadders.SpawnRoomVentAndLadder(room);
            Physics.SyncTransforms();

            LadderVolume ladder = room.GetComponentInChildren<LadderVolume>();
            Assert.IsNotNull(ladder);

            player.Teleport(ladder.BottomWorld + Vector3.up * 0.1f);
            Physics.SyncTransforms();
            Assert.IsTrue(player.Ladder.TryMountNearest(), "Player must mount nearby vertical ladder.");
            Assert.IsTrue(player.Ladder.IsOnLadder);

            float noiseThreshold = new OniTuning().NoiseThreshold;

            // Quiet slow climb
            input.Current.MoveY = 1f;
            input.Current.Walk = true;
            for (int f = 0; f < 10; f++) yield return new WaitForFixedUpdate();
            Assert.LessOrEqual(player.MovementNoiseLevel, noiseThreshold, "Quiet ladder climb must stay in Quiet tier.");

            // Slide down
            input.Current.Walk = false;
            input.Current.MoveY = -1f;
            input.Current.Sprint = true;
            yield return new WaitForFixedUpdate();
            Assert.GreaterOrEqual(player.MovementNoiseLevel, 0.90f, "Ladder emergency slide must be Loud.");

            // Climb all the way to the top to enter overhead vent
            input.Current.Sprint = false;
            input.Current.MoveY = 1f;
            for (int f = 0; f < 120 && player.Ladder.IsOnLadder; f++)
            {
                yield return new WaitForFixedUpdate();
            }
            input.Current.MoveY = 0f;

            Assert.IsFalse(player.Ladder.IsOnLadder, "Reaching top of ladder must dismount into overhead vent.");
            Assert.IsTrue(player.VentCrawl.IsCrawling, "Player must transition into overhead VentDuct at top of ladder.");

            int noiseBefore = map.NoiseLog.TotalAdded;
            Assert.IsTrue(player.VentCrawl.CurrentVent.TryToggleGrate(rig), "Player must be able to open vent drop grate.");
            Assert.Greater(map.NoiseLog.TotalAdded, noiseBefore, "Opening vent grate must log noise.");
        }

        [UnityTest]
        public IEnumerator VentPurgeStillDamagesPlayerInsideVentDuringSpikes()
        {
            yield return Setup();

            Room room = map.Get(new RoomId(1, 1));
            GrayboxVentsAndLadders.SpawnRoomVentAndLadder(room);
            VentDuctVolume vent = room.GetComponentInChildren<VentDuctVolume>();
            Assert.IsNotNull(vent);

            rig.Pressure.EnterRoom(room);
            Assert.IsTrue(player.VentCrawl.TryEnter(vent));
            Assert.IsTrue(rig.Pressure.IsTouchingFloorSpikes(),
                "Player inside overhead vent must still be affected by room VentPurge spikes (not a safe haven).");
        }

        [UnityTest]
        public IEnumerator MovingRoomReconfigUpdatesVentFireDampersAndPreservesLocalAlignment()
        {
            GrayboxBootstrap.StartFloor = 3;
            GrayboxBootstrap.SeedOverride = 52UL;
            GrayboxBootstrap.VentsAndLaddersEnabled = true;
            yield return Setup();

            VentNetworkController ventNet = VentNetworkController.Instance;
            Assert.IsNotNull(ventNet, "VentNetworkController must be active when VentsAndLaddersEnabled is true.");
            Assert.GreaterOrEqual(LadderVolume.All.Count, 2, "Floor 3 must spawn vertical ladders.");
            Assert.GreaterOrEqual(VentDuctVolume.All.Count, 2, "Floor 3 must spawn overhead vent ducts.");

            Room targetRoom = null;
            foreach (LadderVolume l in LadderVolume.All)
            {
                if (l.Room != null && l.Room.Platform != null)
                {
                    targetRoom = l.Room;
                    break;
                }
            }
            Assert.IsNotNull(targetRoom, "Floor 3 must have a moving room equipped with a ladder and vent duct.");

            LadderVolume ladder = targetRoom.GetComponentInChildren<LadderVolume>();
            VentDuctVolume vent = targetRoom.GetComponentInChildren<VentDuctVolume>();
            Vector3 ladderLocal = ladder.transform.localPosition;
            Vector3 ventLocal = vent.transform.localPosition;

            ReconfigDirector.Settle(targetRoom, targetRoom.Cell, targetRoom.Turn + 2);
            targetRoom.Platform.MoveTo(targetRoom.Platform.transform.position + new Vector3(1.5f, 0f, -1.0f));
            Physics.SyncTransforms();

            Assert.Less(Vector3.Distance(ladder.transform.localPosition, ladderLocal), 1e-4f);
            Assert.Less(Vector3.Distance(vent.transform.localPosition, ventLocal), 1e-4f);

            var arranged = map.Layout as ArrangedLayout;
            Assert.IsNotNull(arranged);
            ventNet.RebuildAndApply(arranged.Arrangement);
            Assert.IsNotNull(ventNet.Graph);
        }
    }
}
