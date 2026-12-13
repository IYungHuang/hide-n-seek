using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class InteriorStructuresPlayTests
    {
        private GrayboxGame game;
        private PlayerRig rig;
        private PlayerController player;
        private ScriptedPlayerInput input;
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

        private Room PickTestRoom()
        {
            // PlayMode tests run with props off, so room (1, 1) is bare.
            return map.Get(new RoomId(1, 1));
        }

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
        public IEnumerator WireMeshAllowsSightButBlocksGrabAndNavGrid()
        {
            yield return Setup();

            Room room = PickTestRoom();
            var meshPreset = new RoomStructurePreset("TestWireMesh", InteriorBlockSpec.WireMesh(0f, 0f, 0f, 3.6f));
            GameObject spawned = GrayboxInteriorStructures.SpawnPreset(room, meshPreset);
            Assert.IsNotNull(spawned);

            // Place Oni on -Z side facing +Z, Player on +Z side of the wire mesh.
            oni.enabled = false;
            Vector3 c = room.Center;
            PlaceOni(c + Vector3.back * 1.6f, Vector3.forward);
            PlacePlayer(c + Vector3.forward * 1.6f, Vector3.back);

            Assert.IsTrue(oni.EvaluateSight(rig), "Oni must be able to see player through A-2 WireMesh.");

            bool solidHit = OniController.LinecastIgnoringSelf(oni.transform, oni.EyePosition, player.ChestPoint, out RaycastHit hit);
            Assert.IsTrue(solidHit, "Solid grab/wall linecast (Queries) must hit the wire mesh.");
            Assert.AreEqual(GrayboxLayers.SeeThroughBarrier, hit.collider.gameObject.layer,
                "Upper wire mesh collider must live on GrayboxLayers.SeeThroughBarrier.");

            // Verify NavBlocks builds a grid even when the room has 0 movable props, and blocks the mesh centre.
            BodySpec breaker = OniArchetypeCatalog.For(OniArchetype.Breaker).Body();
            RoomNavGrid grid = NavBlocks.Grid(map, room, breaker, 1.6f, System.Array.Empty<PropBox>(), everyEdge: true);
            Assert.IsNotNull(grid, "Room with interior structure must produce a non-null RoomNavGrid even with 0 movable props.");
            Assert.IsTrue(grid.IsBlocked(c.x, c.z, allowCrouch: true), "Wire mesh must block navigation across its centre.");
        }

        [UnityTest]
        public IEnumerator HalfPartitionBlocksCrouchingSightButExposesStandingPlayer()
        {
            yield return Setup();

            Room room = PickTestRoom();
            var coverPreset = new RoomStructurePreset("TestHalfPartition", new[]
            {
                InteriorBlockSpec.HalfPartition(0f, 0f, 0f, 3.2f)
            });
            GrayboxInteriorStructures.SpawnPreset(room, coverPreset);

            oni.enabled = false;
            Vector3 c = room.Center;
            PlaceOni(c + Vector3.back * 5f, Vector3.forward);
            PlacePlayer(c + Vector3.forward * 0.55f, Vector3.back);

            Assert.IsTrue(oni.EvaluateSight(rig), "Standing player (SightPoint ~1.50m) should be seen over 1.10m HalfPartition.");

            // Crouch and let the posture settle below 1.10 m (the test is about sight, not the crouch key).
            player.PostureState.Set(Posture.Crouch);
            for (int f = 0; f < 30; f++)
            {
                yield return null;
            }

            // Re-pin positions in case of minor physics drift.
            // Teleport snaps the posture back to standing, so only the frozen oni is put back.
            PlaceOni(c + Vector3.back * 5f, Vector3.forward);

            Assert.AreEqual(Posture.Crouch, player.Posture, "Player should be crouched.");
            // The oni's eye is EyeHeight above its capsule's centre (a Breaker's is about 1.9 m off the floor), so close to the
            // wall it looks down over it; from across the room a body crouched against the wall is under the line.
            Debug.Log($"HALFPARTITION eye {oni.EyePosition.y - c.y:F2} m, crouched sight point {player.SightPoint.y - c.y:F2} m");
            Assert.IsFalse(oni.EvaluateSight(rig), "Crouching player against a 1.10m HalfPartition must be hidden from an oni 5 m away.");
        }

        [UnityTest]
        public IEnumerator TurnedPresetKeepsAllSixDoorwaysReachable()
        {
            yield return Setup();

            Room room = PickTestRoom();
            // A preset turned 120 degrees inside the room (rotation step 2), as the room builder may place it.
            GameObject spawned = GrayboxInteriorStructures.SpawnPreset(room, RoomStructurePreset.DiagonalWireMeshAndCover, rotationStep: 2);
            Assert.IsNotNull(spawned);
            Physics.SyncTransforms();

            BodySpec breaker = OniArchetypeCatalog.For(OniArchetype.Breaker).Body();
            List<WallBlock> walls = NavBlocks.WallsAround(room);
            int interiorCount = 0;
            for (int i = 0; i < walls.Count; i++)
            {
                if (walls[i].KeptInLanes)
                {
                    interiorCount++;
                }
            }

            Assert.GreaterOrEqual(interiorCount, 3, "Rotated room should expose wire mesh (2 parts) + half partition to NavBlocks.");

            RoomNavGrid grid = NavBlocks.Grid(map, room, breaker, 1.6f, System.Array.Empty<PropBox>(), walls, everyEdge: true);
            Assert.IsNotNull(grid);

            for (int edge = 0; edge < 6; edge++)
            {
                Assert.IsTrue(NavBlocks.EdgeFits(grid, room, edge, breaker, allowCrouch: false),
                    $"Edge {edge} must remain reachable for Breaker with the preset turned 120 degrees.");
            }
        }

        [UnityTest]
        public IEnumerator WireMeshAllowsFlashlightStunThroughMesh()
        {
            yield return Setup();

            Room room = PickTestRoom();
            var meshPreset = new RoomStructurePreset("TestWireMeshStrobe", InteriorBlockSpec.WireMesh(0f, 0f, 0f, 3.6f));
            GameObject spawned = GrayboxInteriorStructures.SpawnPreset(room, meshPreset);
            Assert.IsNotNull(spawned);

            Vector3 c = room.Center;
            PlaceOni(c + Vector3.back * 1.6f, Vector3.forward);
            PlacePlayer(c + Vector3.forward * 1.6f, Vector3.back);
            yield return null;

            rig.Inventory.Slot = PickupType.TacticalFlashlight;
            Assert.IsFalse(oni.IsStunned);
            Assert.IsTrue(rig.Flashlight.TryStrobe(), "Player must be able to fire flashlight strobe.");
            Assert.IsTrue(oni.IsStunned, "Oni on the far side of A-2 WireMesh must be stunned by the strobe.");
            Assert.IsTrue(rig.Flashlight.IsSeenBy(oni, FlashlightRules.DazzleLux, out float lux),
                $"Flashlight strobe dazzle beam must reach oni through A-2 WireMesh (lux={lux:F2}).");

            // Control: a solid TallPartition blocks the strobe beam completely.
            Object.DestroyImmediate(spawned);
            var wallPreset = new RoomStructurePreset("TestTallWallControl", new[]
            {
                InteriorBlockSpec.TallPartition(0f, 0f, 0f, 3.6f)
            });
            GrayboxInteriorStructures.SpawnPreset(room, wallPreset);
            Physics.SyncTransforms();

            Assert.IsFalse(rig.Flashlight.IsSeenBy(oni, FlashlightRules.DazzleLux, out _),
                "Control: solid TallPartition must block the flashlight dazzle beam.");
        }

        [UnityTest]
        public IEnumerator WireMeshForcesNavGridPathAroundEnds()
        {
            yield return Setup();

            Room room = PickTestRoom();
            var meshPreset = new RoomStructurePreset("TestWireMeshNav", InteriorBlockSpec.WireMesh(0f, 0f, 0f, 3.6f));
            GameObject spawned = GrayboxInteriorStructures.SpawnPreset(room, meshPreset);
            Assert.IsNotNull(spawned);

            BodySpec breaker = OniArchetypeCatalog.For(OniArchetype.Breaker).Body();
            RoomNavGrid grid = NavBlocks.Grid(map, room, breaker, 1.6f, System.Array.Empty<PropBox>(), everyEdge: true);
            Assert.IsNotNull(grid);

            Vector3 c = room.Center;
            float startX = c.x;
            float startZ = c.z - 1.6f;
            float goalX = c.x;
            float goalZ = c.z + 1.6f;

            Assert.IsFalse(grid.StraightClear(startX, startZ, goalX, goalZ, allowCrouch: true),
                "Straight line across A-2 WireMesh must not be clear.");

            Assert.IsTrue(grid.NextWaypoint(startX, startZ, goalX, goalZ, out float wx, out float wz),
                "RoomNavGrid must find a detour waypoint around A-2 WireMesh.");
            Assert.Greater(Mathf.Abs(wx - c.x), 0.5f,
                $"Detour waypoint ({wx:F2}, {wz:F2}) should steer toward the end of the wire mesh rather than straight through its centre ({c.x:F2}).");
        }

        [UnityTest]
        public IEnumerator InspectionPlatformSupportsJumpUpSpikesAndLandingNoise()
        {
            yield return Setup();

            Room room = PickTestRoom();
            var platformPreset = new RoomStructurePreset("TestPlatform", InteriorBlockSpec.InspectionPlatform(0.60f, 0f, 0f));
            GrayboxInteriorStructures.SpawnPreset(room, platformPreset);
            Physics.SyncTransforms();

            oni.enabled = false;
            Vector3 c = room.Center;
            // Stand outside the +X vertical face (edge at +1.80) facing -X, settle on floor, then walk in and jump onto the 0.75 m deck.
            PlacePlayer(c + new Vector3(2.45f, 0f, 0f), Vector3.left);
            rig.Pressure.EnterRoom(room);
            for (int f = 0; f < 10; f++)
            {
                yield return null;
            }

            input.Current.MoveY = 1f;
            float walkStart = Time.time;
            while (player.transform.position.x > c.x + 2.15f && Time.time - walkStart < 2f)
            {
                yield return null;
            }

            input.Current.Jump = true;
            yield return new WaitForFixedUpdate();
            yield return null;
            input.Current.Jump = false;

            for (int f = 0; f < 70; f++)
            {
                if (player.transform.position.y - c.y >= 0.70f && player.IsGrounded && player.transform.position.x <= c.x + 1.50f)
                {
                    break;
                }
                yield return null;
            }
            input.Current.MoveY = 0f;

            Assert.GreaterOrEqual(player.transform.position.y - c.y, 0.70f, "Player must jump onto and finish standing on top of the 0.75 m platform.");
            Assert.IsTrue(rig.Pressure.IsTouchingFloorSpikes(),
                "Standing on A-4 InspectionPlatform must still count for room spikes (not a safe haven).");

            // Drop off the +Z vertical edge and confirm landing noise triggers.
            PlacePlayer(c + new Vector3(0.60f, 0.80f, 0.65f), Vector3.forward);
            yield return null;
            input.Current.MoveY = 1f;
            bool noisy = false;
            for (int f = 0; f < 60; f++)
            {
                if (player.IsLandingNoisy)
                {
                    noisy = true;
                    break;
                }
                yield return null;
            }
            input.Current.MoveY = 0f;

            Assert.IsTrue(noisy, "Dropping off the 0.75 m platform edge must trigger landing noise.");
        }

        [UnityTest]
        public IEnumerator HalfShutterBlocksBreakerNavButAllowsStalkerAndPlayer()
        {
            yield return Setup();

            Room room = PickTestRoom();
            var shutterPreset = new RoomStructurePreset("TestHalfShutter", InteriorBlockSpec.HalfShutterWall(0f, 0f, 0f, 3.2f, 1.8f));
            GrayboxInteriorStructures.SpawnPreset(room, shutterPreset);
            Physics.SyncTransforms();

            Vector3 c = room.Center;
            BodySpec breaker = OniArchetypeCatalog.For(OniArchetype.Breaker).Body();
            RoomNavGrid breakerGrid = NavBlocks.Grid(map, room, breaker, 1.6f, System.Array.Empty<PropBox>(), everyEdge: true);
            Assert.IsTrue(breakerGrid.IsBlocked(c.x, c.z, allowCrouch: true), "Breaker must be blocked by 1.20 m HalfShutter.");

            BodySpec stalker = OniArchetypeCatalog.For(OniArchetype.Stalker).Body();
            RoomNavGrid stalkerGrid = NavBlocks.Grid(map, room, stalker, 2.0f, System.Array.Empty<PropBox>(), everyEdge: true);
            Assert.IsTrue(stalkerGrid.IsBlocked(c.x, c.z, allowCrouch: false), "Standing Stalker must be blocked under 1.20 m HalfShutter.");
            Assert.IsFalse(stalkerGrid.IsBlocked(c.x, c.z, allowCrouch: true), "Crouching Stalker must fit under 1.20 m HalfShutter.");

            BodySpec survivor = BodySpec.Player();
            RoomNavGrid playerGrid = NavBlocks.Grid(map, room, survivor, 1.4f, System.Array.Empty<PropBox>(), everyEdge: true);
            Assert.IsFalse(playerGrid.IsBlocked(c.x, c.z, allowCrouch: true), "Crouching Survivor must fit under 1.20 m HalfShutter.");
        }

        [UnityTest]
        public IEnumerator ServiceWindowAllowsSightThroughOpeningButBlocksOniNav()
        {
            yield return Setup();

            Room room = PickTestRoom();
            var windowPreset = new RoomStructurePreset("TestServiceWindow", InteriorBlockSpec.ServiceWindowWall(0f, 0f, 0f, 2.8f, 1.2f));
            GrayboxInteriorStructures.SpawnPreset(room, windowPreset);
            Physics.SyncTransforms();

            oni.enabled = false;
            Vector3 c = room.Center;
            PlaceOni(c + Vector3.back * 1.6f, Vector3.forward);
            PlacePlayer(c + Vector3.forward * 1.6f, Vector3.back);

            Assert.IsTrue(oni.EvaluateSight(rig), "Oni must see standing player through A-5b ServiceWindow opening.");

            BodySpec standard = OniArchetypeCatalog.For(OniArchetype.Standard).Body();
            RoomNavGrid grid = NavBlocks.Grid(map, room, standard, 1.6f, System.Array.Empty<PropBox>(), everyEdge: true);
            Assert.IsTrue(grid.IsBlocked(c.x, c.z, allowCrouch: true), "ServiceWindow sill must block Oni navigation across the window.");
        }

        [UnityTest]
        public IEnumerator InteriorStructuresFollowMovingRoomPlatformAndKeepNavGridSynced()
        {
            GrayboxBootstrap.StartFloor = 3;
            GrayboxBootstrap.SeedOverride = 52UL;
            yield return Setup();

            Room targetRoom = null;
            foreach (Room r in Object.FindObjectsOfType<Room>())
            {
                if (r.Platform != null)
                {
                    targetRoom = r;
                    break;
                }
            }
            Assert.IsNotNull(targetRoom, "Floor 3 must have at least one room with a RoomPlatform.");

            GameObject spawned = GrayboxInteriorStructures.SpawnPreset(targetRoom, RoomStructurePreset.OffsetInspectionPlatform);
            Assert.IsNotNull(spawned);
            Physics.SyncTransforms();

            InteriorStructureBlock[] blocks = targetRoom.GetComponentsInChildren<InteriorStructureBlock>(false);
            var initialLocals = new List<(Vector3 Pos, Quaternion Rot)>(blocks.Length);
            for (int i = 0; i < blocks.Length; i++)
            {
                initialLocals.Add((blocks[i].transform.localPosition, blocks[i].transform.localRotation));
            }

            // Simulate B-029 room reconfiguration: turn 120 degrees and translate the platform.
            ReconfigDirector.Settle(targetRoom, targetRoom.Cell, targetRoom.Turn + 2);
            targetRoom.Platform.MoveTo(targetRoom.Platform.transform.position + new Vector3(1.5f, 0f, -1.0f));
            Physics.SyncTransforms();

            for (int i = 0; i < blocks.Length; i++)
            {
                Assert.Less(Vector3.Distance(blocks[i].transform.localPosition, initialLocals[i].Pos), 1e-4f,
                    $"Interior block {i} local position drifted after B-029 move/rotation.");
                Assert.Less(Quaternion.Angle(blocks[i].transform.localRotation, initialLocals[i].Rot), 0.05f,
                    $"Interior block {i} local rotation drifted after B-029 move/rotation.");
            }

            List<WallBlock> walls = NavBlocks.WallsAround(targetRoom);
            int interiorWalls = 0;
            for (int i = 0; i < walls.Count; i++)
            {
                if (walls[i].KeptInLanes)
                {
                    interiorWalls++;
                }
            }
            Assert.GreaterOrEqual(interiorWalls, 3, "NavBlocks.WallsAround must expose the rotated platform's nav-only drop-off borders.");

            BodySpec breaker = OniArchetypeCatalog.For(OniArchetype.Breaker).Body();
            RoomNavGrid grid = NavBlocks.Grid(map, targetRoom, breaker, 1.6f, System.Array.Empty<PropBox>(), walls, everyEdge: true);
            Assert.IsNotNull(grid);
            for (int edge = 0; edge < 6; edge++)
            {
                Assert.IsTrue(NavBlocks.EdgeFits(grid, targetRoom, edge, breaker, allowCrouch: false),
                    $"Edge {edge} must remain reachable for Breaker after B-029 move and 120-degree rotation.");
            }
        }

        [UnityTest]
        public IEnumerator FurnishedFloorWithInteriorStructuresAndPropsKeepsAllDoorwaysUsable()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = 42UL;
            GrayboxBootstrap.InteriorStructuresEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            yield return Setup();

            InteriorStructureBlock[] allBlocks = Object.FindObjectsOfType<InteriorStructureBlock>();
            Assert.GreaterOrEqual(allBlocks.Length, 3,
                "Furnished floor generation with InteriorStructuresEnabled must spawn Plan A interior structures.");

            BodySpec breaker = OniArchetypeCatalog.For(OniArchetype.Breaker).Body();
            foreach (Room room in Object.FindObjectsOfType<Room>())
            {
                if (room.GetComponentsInChildren<InteriorStructureBlock>(false).Length == 0)
                {
                    continue;
                }

                RoomId rid = RoomMap.ToId(room);
                IReadOnlyList<PropBox> props = map.PropsIn(rid);
                RoomNavGrid grid = NavBlocks.Grid(map, room, breaker, 1.6f, props, everyEdge: false);
                if (grid == null)
                {
                    continue;
                }

                for (int edge = 0; edge < 6; edge++)
                {
                    if (!map.Layout.TryGetNeighbor(rid, edge, out _))
                    {
                        continue;
                    }

                    Assert.IsTrue(NavBlocks.EdgeFits(grid, room, edge, breaker, allowCrouch: false),
                        $"Room ({rid.Q},{rid.R}) edge {edge} must remain usable for Breaker with both interior structures and props.");
                }
            }
        }
    }
}
