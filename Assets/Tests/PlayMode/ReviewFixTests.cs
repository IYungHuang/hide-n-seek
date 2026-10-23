using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class ReviewFixTests
    {
        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.SkipMenu = true;
            Time.captureFramerate = 0;
        }

        private static IEnumerator Load(int players, bool skipMenu)
        {
            GrayboxBootstrap.PlayerCount = players;
            GrayboxBootstrap.SkipMenu = skipMenu;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        private static bool Sees(Camera camera, int layer) => (camera.cullingMask & (1 << layer)) != 0;

        [UnityTest]
        public IEnumerator ThePreviewDoesNotShowTheOnisButPlayAndTheGodViewDo()
        {
            yield return Load(1, false);
            GrayboxGame game = GrayboxGame.Instance;
            game.SelectPlayers(2);

            Assert.IsFalse(Sees(game.Preview.Camera, GrayboxLayers.Oni), "the opening must not give the oni starts away");
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                Assert.AreEqual(GrayboxLayers.Oni, oni.gameObject.layer);
            }

            foreach (OniVisionFan fan in Object.FindObjectsOfType<OniVisionFan>())
            {
                Assert.AreEqual(GrayboxLayers.Oni, fan.FanLayer, "vision fans hide with their oni");
            }

            foreach (PlayerRig rig in game.Players)
            {
                Assert.IsTrue(Sees(rig.Camera, GrayboxLayers.Oni));
                Assert.IsTrue(Sees(rig.GodView.Camera, GrayboxLayers.Oni), "the god view still shows the onis");
            }
        }

        [UnityTest]
        public IEnumerator SpikesStayUpWhileAnyPlayerNeedsThem()
        {
            yield return Load(2, true);
            GrayboxGame game = GrayboxGame.Instance;
            RoomHazard hazard = game.Map.Nearest(game.Players[0].transform.position).Hazard;
            object p1 = game.Players[0];
            object p2 = game.Players[1];

            hazard.Request(p1, true);
            hazard.Request(p2, false);
            Assert.IsTrue(hazard.IsActive, "one player's safe timer does not retract the other's spikes");
            hazard.Request(p1, false);
            Assert.IsFalse(hazard.IsActive);
            yield return null;
        }

        [UnityTest]
        public IEnumerator BackToTheMenuTearsTheMatchDownAndAnotherCanBeChosen()
        {
            yield return Load(1, false);
            GrayboxGame game = GrayboxGame.Instance;
            game.SelectPlayers(2);
            yield return null;

            game.BackToMenu();
            yield return null;
            Assert.AreEqual(MatchPhase.ModeSelect, game.Flow.Phase);
            Assert.AreEqual(0, game.Players.Count);
            Assert.AreEqual(0, Object.FindObjectsOfType<PlayerRig>().Length);
            Assert.AreEqual(0, Object.FindObjectsOfType<OniController>().Length);
            Assert.IsTrue(game.Preview.Camera.enabled);

            game.SelectPlayers(1);
            yield return null;
            Assert.AreEqual(1, game.Players.Count);
            Assert.AreEqual(1, Object.FindObjectsOfType<PlayerRig>().Length);
            Assert.AreEqual(2, Object.FindObjectsOfType<OniController>().Length, "a fresh pair of onis, not four");
            game.SetReady(0, true);
            Assert.IsTrue(game.IsSimulationRunning);
        }

        [UnityTest]
        public IEnumerator BackToTheMenuAlsoWorksFromTheResultScreen()
        {
            yield return Load(1, false);
            GrayboxGame game = GrayboxGame.Instance;
            game.SelectPlayers(2);
            game.SetReady(0, true);
            game.SetReady(1, true);
            game.OnPlayerDown(game.Players[0], "test");
            game.OnPlayerDown(game.Players[1], "test");
            Assert.AreEqual(MatchPhase.Over, game.Flow.Phase);

            game.BackToMenu();
            Assert.AreEqual(MatchPhase.ModeSelect, game.Flow.Phase);
            Assert.IsFalse(game.RoundOver);
            Assert.AreEqual("", game.Message);
            yield return null;
        }
    }
}
