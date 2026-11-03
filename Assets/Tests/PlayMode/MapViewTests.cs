using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class MapViewTests
    {
        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            Time.captureFramerate = 0;
        }

        private static IEnumerator Load(int players)
        {
            GrayboxBootstrap.PlayerCount = players;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        private static bool Sees(Camera camera, int layer) => (camera.cullingMask & (1 << layer)) != 0;

        [UnityTest]
        public IEnumerator MapCameraTiltsFortyFiveDegreesAndFramesTheWholeMaze()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            MapView view = game.Players[0].GodView;
            Camera cam = view.Camera;
            Assert.AreEqual(45f, view.TiltDegrees);
            Assert.AreEqual(45f, cam.transform.eulerAngles.x, 0.5f, "looks down at 45 degrees");

            foreach (Door door in game.Map.Doors)
            {
                foreach (RoomId id in new[] { door.RoomA, door.RoomB })
                {
                    Vector3 point = cam.WorldToViewportPoint(game.Map.Get(id).Center);
                    Assert.Greater(point.z, 0f);
                    Assert.That(point.x, Is.InRange(0f, 1f), "room " + id + " is on screen");
                    Assert.That(point.y, Is.InRange(0f, 1f), "room " + id + " is on screen");
                }
            }
        }

        [UnityTest]
        public IEnumerator RotateAndZoomAreClamped()
        {
            yield return Load(2);
            MapView view = GrayboxGame.Instance.Players[0].GodView;
            float start = view.Distance;

            for (int i = 0; i < 200; i++)
            {
                view.Zoom(0.5f);
            }

            float closest = view.Distance;
            Assert.Less(closest, start);
            Assert.Greater(closest, 1f, "cannot zoom into the floor");

            for (int i = 0; i < 200; i++)
            {
                view.Zoom(-0.5f);
            }

            Assert.Greater(view.Distance, start);
            Assert.Less(view.Distance, start * 3f, "cannot zoom out to nothing");

            view.Rotate(100000f);
            Assert.That(view.Yaw, Is.InRange(0f, 360f));
            Assert.AreEqual(45f, view.Camera.transform.eulerAngles.x, 0.5f, "rotating keeps the tilt");
        }

        [UnityTest]
        public IEnumerator WallsAreTallForPlayersAndLowForTheMap()
        {
            yield return Load(2);
            int low = 0;
            int tall = 0;
            foreach (Renderer renderer in Object.FindObjectsOfType<Renderer>())
            {
                if (renderer.gameObject.layer == GrayboxLayers.MapWall)
                {
                    low++;
                    Assert.IsNull(renderer.GetComponent<Collider>(), "low map walls are only drawn");
                    Assert.Less(renderer.bounds.size.y, 1f);
                }
                else if (renderer.gameObject.layer == GrayboxLayers.TallWall && !IsDoorFrameModel(renderer.transform))
                {
                    tall++;
                    Assert.IsNotNull(renderer.GetComponent<Collider>(), "tall walls still block");
                }
            }

            Assert.Greater(low, 10);
            Assert.Greater(tall, 10);
        }

        /// <summary>The door frame models are for the eye only (D-061): hidden post and beam boxes block in their place.</summary>
        private static bool IsDoorFrameModel(Transform part)
        {
            for (Transform each = part; each != null; each = each.parent)
            {
                if (each.name == "BunkerDoorFrame" || each.name == "FallenDoorFrame")
                {
                    return true;
                }
            }

            return false;
        }

        [UnityTest]
        public IEnumerator CullingMasksSeparateTheTwoWorlds()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            foreach (PlayerRig rig in game.Players)
            {
                Assert.IsFalse(Sees(rig.Camera, GrayboxLayers.MapWall), "players do not draw the low map walls");
                Assert.IsTrue(Sees(rig.Camera, GrayboxLayers.TallWall));
                Assert.IsTrue(Sees(rig.Camera, 0));

                Camera map = rig.GodView.Camera;
                Assert.IsFalse(Sees(map, GrayboxLayers.TallWall), "the map does not draw tall walls");
                Assert.IsTrue(Sees(map, GrayboxLayers.MapWall));
                Assert.IsTrue(Sees(map, 0), "floor, onis and vision fans");
                Assert.IsTrue(Sees(map, GrayboxLayers.FirstBody), "player markers");
                Assert.IsTrue(Sees(map, GrayboxLayers.FirstBody + 1), "player markers");
            }
        }

        [UnityTest]
        public IEnumerator AnOutPlayersHalfShowsTheMapAndALivePlayersDoesNot()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig a = game.Players[0];
            PlayerRig b = game.Players[1];
            Assert.AreEqual(PlayerView.FirstPerson, b.View);
            Assert.IsFalse(b.GodView.Camera.enabled);

            game.OnPlayerDown(b, "test");

            Assert.AreEqual(PlayerView.God, b.View);
            Assert.IsFalse(b.Camera.enabled);
            Assert.IsTrue(b.GodView.Camera.enabled);
            Assert.AreEqual(new Rect(0.5f, 0f, 0.5f, 1f), b.GodView.Camera.rect, "stays in their own half");
            Assert.AreEqual(PlayerView.FirstPerson, a.View, "the survivor still sees the maze from inside");
            Assert.IsTrue(a.Camera.enabled);
            Assert.IsFalse(a.GodView.Camera.enabled, "the live player never gets the god view");
        }

        [UnityTest]
        public IEnumerator AnEscapedPlayerAlsoGetsTheMap()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            game.PlayerEscaped(game.Players[0]);
            Assert.AreEqual(PlayerView.God, game.Players[0].View);
            Assert.IsTrue(game.Players[0].GodView.Camera.enabled);
        }

        [UnityTest]
        public IEnumerator ToggleSwitchesBetweenTheMapAndWatchingTheTeammate()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig a = game.Players[0];
            PlayerRig b = game.Players[1];

            b.ToggleView();
            Assert.AreEqual(PlayerView.FirstPerson, b.View, "toggling does nothing while alive");

            game.OnPlayerDown(b, "test");
            b.ToggleView();
            Assert.AreEqual(PlayerView.Spectate, b.View);
            Assert.IsTrue(b.SpectateCamera.enabled);
            Assert.IsFalse(b.GodView.Camera.enabled);
            Assert.AreSame(a.Camera.transform, b.SpectateCamera.transform.parent, "sees through the teammate's eyes");

            b.ToggleView();
            Assert.AreEqual(PlayerView.God, b.View);
            Assert.IsFalse(b.SpectateCamera.enabled);
            Assert.IsTrue(b.GodView.Camera.enabled);
        }

        [UnityTest]
        public IEnumerator WatchingFallsBackToTheMapWhenTheTeammateIsGone()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig a = game.Players[0];
            PlayerRig b = game.Players[1];
            game.OnPlayerDown(b, "test");
            b.ToggleView();
            Assert.AreEqual(PlayerView.Spectate, b.View);

            game.PlayerEscaped(a);
            yield return null;
            yield return null;
            Assert.AreEqual(PlayerView.God, b.View, "nobody left to watch");
        }

        [UnityTest]
        public IEnumerator ResetPutsEveryoneBackInsideTheMaze()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig b = game.Players[1];
            game.OnPlayerDown(b, "test");
            b.ToggleView();

            game.ResetRound();
            Assert.AreEqual(PlayerView.FirstPerson, b.View);
            Assert.IsTrue(b.Camera.enabled);
            Assert.IsFalse(b.GodView.Camera.enabled);
            Assert.IsFalse(b.SpectateCamera.enabled);
        }

        [UnityTest]
        public IEnumerator SinglePlayerHasNoMapViewAndKeepsItsCamera()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            Assert.IsNull(game.Players[0].GodView);
            game.OnPlayerDown("test");
            Assert.IsTrue(game.Players[0].Camera.enabled, "single-player looks the same as before");
        }

        [UnityTest]
        public IEnumerator FogIsOffAndLightIsBrightOnlyWhileTheMapRenders()
        {
            yield return Load(2);
            MapView view = GrayboxGame.Instance.Players[0].GodView;
            bool fog = RenderSettings.fog;
            Color ambient = RenderSettings.ambientLight;
            Assert.IsTrue(fog);

            view.gameObject.SendMessage("OnPreRender");
            Assert.IsFalse(RenderSettings.fog);
            Assert.Greater(RenderSettings.ambientLight.grayscale, ambient.grayscale);

            view.gameObject.SendMessage("OnPostRender");
            Assert.IsTrue(RenderSettings.fog);
            Assert.AreEqual(ambient, RenderSettings.ambientLight);
        }
    }
}
