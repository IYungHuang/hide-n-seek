using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class FloorSurfacesPlayTests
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

        private Room PickTestRoom() => map.Get(new RoomId(1, 1));

        private void PlacePlayer(Vector3 position, Vector3 facing)
        {
            player.Teleport(position + Vector3.up * 0.1f);
            player.transform.rotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z), Vector3.up);
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator WaterWalkIsNoisyAndGravelRunIsLoud()
        {
            yield return Setup();

            Room room = PickTestRoom();
            RoomSurfaceLayer layer = room.gameObject.AddComponent<RoomSurfaceLayer>();
            layer.AddZone(FloorSurfaceZone.Circle(SurfaceKind.Water, -2f, 0f, 1.8f));
            layer.AddZone(FloorSurfaceZone.Circle(SurfaceKind.Gravel, 2f, 0f, 1.8f));

            Vector3 c = room.Center;

            float noiseThreshold = new OniTuning().NoiseThreshold;
            // Walk in Water -> MovementNoiseLevel > NoiseThreshold (0.20)
            PlacePlayer(c + Vector3.left * 2f, Vector3.forward);
            input.Current.MoveY = 1f;
            input.Current.Walk = true;
            for (int f = 0; f < 10; f++) yield return null;
            Assert.AreEqual(SurfaceKind.Water, player.CurrentSurface);
            Assert.Greater(player.MovementNoiseLevel, noiseThreshold,
                "Walking in Water must exceed Quiet threshold (0.30 > 0.20).");

            // Walk in Gravel -> Quiet (<= 0.20)
            PlacePlayer(c + Vector3.right * 2f, Vector3.forward);
            for (int f = 0; f < 10; f++) yield return null;
            Assert.AreEqual(SurfaceKind.Gravel, player.CurrentSurface);
            Assert.LessOrEqual(player.MovementNoiseLevel, noiseThreshold,
                "Walking in Gravel must remain Quiet (0.18 <= 0.20).");

            // Run in Gravel -> Loud (>= 0.90)
            input.Current.Walk = false;
            for (int f = 0; f < 10; f++) yield return null;
            Assert.GreaterOrEqual(player.MovementNoiseLevel, 0.90f,
                "Running in Gravel must reach Loud tier (0.95 >= 0.90).");

            input.Current.MoveY = 0f;
        }

        [UnityTest]
        public IEnumerator OilSlickExtendsSlideDistanceAndReducesTraction()
        {
            yield return Setup();

            Room dryRoom = map.Get(new RoomId(1, 1));
            Room oilRoom = map.Get(new RoomId(2, 1));
            RoomSurfaceLayer oilLayer = oilRoom.gameObject.AddComponent<RoomSurfaceLayer>();
            // Place the slick from z = -3.5 to +6.0 so the runner accelerates on dry concrete first,
            // then hits the oil slick with ample room to slide before reaching the far wall.
            oilLayer.AddZone(FloorSurfaceZone.OrientedBox(SurfaceKind.OilSlick, 0f, 1.25f, 0f, 3.0f, 4.75f));

            float drySlideDist = 0f;
            yield return MeasureSlideDistance(dryRoom.Center, d => drySlideDist = d);

            float oilSlideDist = 0f;
            yield return MeasureSlideDistance(oilRoom.Center, d => oilSlideDist = d);

            Debug.Log($"Slide distance: dry={drySlideDist:F2}m, oil={oilSlideDist:F2}m");
            Assert.Greater(oilSlideDist, drySlideDist + 1.0f,
                $"OilSlick slide ({oilSlideDist:F2}m) must travel significantly further than Concrete ({drySlideDist:F2}m).");
        }

        private IEnumerator MeasureSlideDistance(Vector3 roomCenter, System.Action<float> onDone)
        {
            PlacePlayer(roomCenter + Vector3.back * 5.4f, Vector3.forward);
            yield return null;
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;

            for (int f = 0; f < 140; f++)
            {
                yield return null;
                if (player.PlanarVelocity.magnitude >= player.Slide.MinStartSpeed + 0.3f && player.PhysicalPosition.z >= roomCenter.z - 2.8f)
                {
                    break;
                }
            }

            input.Current.Crouch = true;
            yield return null;
            input.Current.Crouch = false;

            Assert.IsTrue(player.IsSliding, "Player must be sprinting fast enough to enter a slide.");
            Vector3 slideStart = player.PhysicalPosition;

            for (int f = 0; f < 140; f++)
            {
                yield return null;
                if (!player.IsSliding)
                {
                    break;
                }
            }

            input.Current.MoveY = 0f;
            input.Current.Sprint = false;
            onDone(Vector3.Distance(slideStart, player.PhysicalPosition));
        }

        [UnityTest]
        public IEnumerator SurfaceLayerFollowsMovingRoomPlatformRotation()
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
            Assert.IsNotNull(targetRoom, "Floor 3 must have a RoomPlatform.");

            RoomSurfaceLayer layer = targetRoom.gameObject.AddComponent<RoomSurfaceLayer>();
            layer.AddZone(FloorSurfaceZone.Circle(SurfaceKind.OilSlick, 2.5f, 0f, 1.0f));

            ReconfigDirector.Settle(targetRoom, targetRoom.Cell, targetRoom.Turn + 2);
            targetRoom.Platform.MoveTo(targetRoom.Platform.transform.position + new Vector3(1.5f, 0f, 0.5f));
            Physics.SyncTransforms();

            Vector3 rotatedOilWorld = targetRoom.transform.TransformPoint(new Vector3(2.5f, 0f, 0f));
            Assert.AreEqual(SurfaceKind.OilSlick, layer.SampleWorld(rotatedOilWorld),
                "Rotated/moved RoomSurfaceLayer must sample OilSlick at the transformed world point.");
            Assert.AreEqual(SurfaceKind.Concrete, layer.SampleWorld(targetRoom.Center),
                "Unpainted room centre must remain Concrete.");
        }

        [UnityTest]
        public IEnumerator InspectionPlatformAutomaticallyProvidesMetalGratingSurface()
        {
            yield return Setup();

            Room room = PickTestRoom();
            GrayboxInteriorStructures.SpawnPreset(room, RoomStructurePreset.OffsetInspectionPlatform);
            Physics.SyncTransforms();

            RoomSurfaceLayer layer = room.GetComponent<RoomSurfaceLayer>();
            Assert.IsNotNull(layer, "Spawning A-4 InspectionPlatform must automatically attach RoomSurfaceLayer.");

            // Deck is centred at local (0.60, 0) with height 0.75 m.
            Vector3 deckTopWorld = room.transform.TransformPoint(new Vector3(0.60f, 0.75f, 0f));
            Assert.AreEqual(SurfaceKind.MetalGrating, layer.SampleWorld(deckTopWorld),
                "Top of A-4 InspectionPlatform must sample as MetalGrating.");

            Vector3 besideFloorWorld = room.transform.TransformPoint(new Vector3(0.60f, 0f, 3.0f));
            Assert.AreEqual(SurfaceKind.Concrete, layer.SampleWorld(besideFloorWorld),
                "Dry concrete beside the platform must remain Concrete.");
        }

        [UnityTest]
        public IEnumerator FurnishedFloorWithFloorSurfacesSpawnsSurfaceLayers()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = 42UL;
            GrayboxBootstrap.FloorSurfacesEnabled = true;
            yield return Setup();

            RoomSurfaceLayer[] layers = Object.FindObjectsOfType<RoomSurfaceLayer>();
            Assert.GreaterOrEqual(layers.Length, 2,
                "Floor generation with FloorSurfacesEnabled must attach RoomSurfaceLayer to rooms.");

            int visualPatches = 0;
            for (int i = 0; i < layers.Length; i++)
            {
                foreach (Transform child in layers[i].transform)
                {
                    if (child.name.StartsWith("Surface_"))
                    {
                        visualPatches++;
                    }
                }
            }
            Assert.GreaterOrEqual(visualPatches, 2, "Floor generation must spawn surface visual decals.");
        }
    }
}
