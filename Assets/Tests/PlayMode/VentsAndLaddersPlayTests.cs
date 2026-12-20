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

        [UnityTest]
        public IEnumerator LadderSmoothMountLookClampingAndEmergencyDrop()
        {
            yield return Setup();

            Room room = map.Get(new RoomId(1, 1));
            GrayboxVentsAndLadders.SpawnRoomVentAndLadder(room);
            Physics.SyncTransforms();

            LadderVolume ladder = room.GetComponentInChildren<LadderVolume>();
            Assert.IsNotNull(ladder);

            Vector3 offsetStart = ladder.BottomWorld + new Vector3(0.75f, 0.1f, 0f);
            player.Teleport(offsetStart);
            Physics.SyncTransforms();

            Assert.IsTrue(player.Ladder.TryMountNearest());
            Assert.AreEqual(LadderState.Mounting, player.Ladder.State, "Mount must start in smooth Mounting state.");
            Assert.Greater(Vector3.Distance(player.PhysicalPosition, ladder.BottomWorld), 0.5f,
                "Mount must not instantaneously teleport player onto ladder axis.");

            // Step through 0.22s mount alignment
            for (int f = 0; f < 16; f++) yield return new WaitForFixedUpdate();
            Assert.AreEqual(LadderState.Climbing, player.Ladder.State, "Mount must finish into Climbing state after 0.22s.");
            Assert.AreEqual(0f, player.Ladder.ClimbRate, 1e-3f, "Stationary on ladder must freeze ClimbRate at 0.");

            // Verify look-around clamping (±115° yaw, -55°..+75° pitch)
            player.Ladder.ApplyLookYaw(300f);
            Assert.AreEqual(LadderRules.MaxLookYawDegrees, player.Ladder.LookYawOffset, 1e-3f);
            player.Ladder.ApplyLookYaw(-600f);
            Assert.AreEqual(-LadderRules.MaxLookYawDegrees, player.Ladder.LookYawOffset, 1e-3f);

            // EmergencyDrop via [Space]
            input.Current.Jump = true;
            yield return new WaitForFixedUpdate();
            input.Current.Jump = false;

            Assert.IsFalse(player.Ladder.IsOnLadder, "Jump must trigger EmergencyDrop.");
            Assert.IsTrue(player.Ladder.TrackingEmergencyDrop, "EmergencyDrop must track fall height for hard-landing check.");
            Assert.Greater(player.Rigid.linearVelocity.y, 1.0f, "EmergencyDrop must apply upward push-off.");
        }

        [UnityTest]
        public IEnumerator VentSmoothEntryFovSqueezeAndQuietVsLoudGrateExit()
        {
            yield return Setup();

            Room room = map.Get(new RoomId(1, 1));
            GrayboxVentsAndLadders.SpawnRoomVentAndLadder(room);
            Physics.SyncTransforms();

            VentDuctVolume vent = room.GetComponentInChildren<VentDuctVolume>();
            Assert.IsNotNull(vent);

            player.Teleport(vent.EntryWorld + new Vector3(0f, -0.4f, -0.4f));
            Physics.SyncTransforms();

            Assert.IsTrue(player.VentCrawl.TryEnter(vent));
            Assert.AreEqual(VentCrawlState.Entering, player.VentCrawl.State, "Vent entry must begin in smooth Entering state.");
            Assert.Less(player.VentCrawl.TransitionBlend01, 0.5f, "Transition blend must ramp smoothly instead of snapping.");

            // Complete 0.28s entry transition
            for (int f = 0; f < 20; f++)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
            }
            Assert.AreEqual(VentCrawlState.Crawling, player.VentCrawl.State);
            Assert.AreEqual(1f, player.VentCrawl.TransitionBlend01, 1e-2f);
            Assert.AreEqual(VentCrawlRules.VentFov, player.Cam.fieldOfView, 0.5f, "Vent crawl must squeeze FOV to 64°.");
            Assert.AreEqual(VentCrawlRules.CrawlCameraHeight, player.Cam.transform.localPosition.y, 0.06f,
                "Vent crawl must lower camera height to 0.55m.");

            // Fast forward crawl -> CrawlFast
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            for (int f = 0; f < 5; f++) yield return new WaitForFixedUpdate();
            Assert.IsTrue(player.VentCrawl.IsMovingFast);
            Assert.IsFalse(player.VentCrawl.IsMovingBackward);

            // Backward crawl -> CrawlBack
            input.Current.Sprint = false;
            input.Current.MoveY = -1f;
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(player.VentCrawl.IsMovingBackward);

            // Advance all the way to the drop grate
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            for (int f = 0; f < 220 && !player.VentCrawl.IsAtGrate; f++) yield return new WaitForFixedUpdate();
            input.Current.MoveY = 0f;
            input.Current.Sprint = false;
            Assert.IsTrue(player.VentCrawl.IsAtGrate, "Player must reach grate peek zone.");

            // Quiet [E] latch open
            Assert.IsTrue(player.VentCrawl.TryInteractGrate());
            Assert.IsTrue(player.VentCrawl.IsQuietOpeningGrate, "At grate, [E] must start quiet latch open.");
            for (int f = 0; f < 45 && player.VentCrawl.IsCrawling; f++)
            {
                yield return new WaitForFixedUpdate();
                yield return null;
            }
            Assert.IsFalse(player.VentCrawl.IsCrawling, "Quiet grate open must finish and exit vent.");
            Assert.IsTrue(vent.IsGrateOpen);
            Assert.AreEqual(VentCrawlRules.QuietGrateOpenNoise, vent.LastGrateNoise, 1e-3f);

            // Wait for 0.28s exit transition to restore FOV cleanly to 72°
            for (int f = 0; f < 30; f++) yield return null;
            Assert.AreEqual(VentCrawlRules.DefaultFov, player.Cam.fieldOfView, 0.25f,
                "Exiting vent must smoothly restore camera FOV back to 72°.");

            // Close grate again and test loud [Space] kick-open
            vent.TryToggleGrate(rig, quiet: true);
            Assert.IsFalse(vent.IsGrateOpen);
            Assert.IsTrue(player.VentCrawl.TryEnter(vent));
            input.Current.Jump = true;
            yield return new WaitForFixedUpdate();
            input.Current.Jump = false;
            Assert.IsFalse(player.VentCrawl.IsCrawling, "[Space] must immediately kick open grate and drop out.");
            Assert.IsTrue(vent.IsGrateOpen);
            Assert.AreEqual(VentCrawlRules.KickGrateOpenNoise, vent.LastGrateNoise, 1e-3f);
            Assert.Greater(VentCrawlRules.KickGrateOpenNoise, VentCrawlRules.QuietGrateOpenNoise);
        }
    }
}
