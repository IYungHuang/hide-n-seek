using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class CrtSignalSourcePlayTests
    {
        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            Time.captureFramerate = 0;
        }

        private static IEnumerator Load(int players = 1)
        {
            GrayboxBootstrap.PlayerCount = players;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }
        }

        [UnityTest]
        public IEnumerator EveryPlayerCameraHasItsOwnTube()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig rig = game.Players[0];

            Assert.IsNotNull(rig.Screen, "rig must own a CrtScreen");
            var effect = rig.Camera.GetComponent<RetroIndustrialCameraEffect>();
            Assert.IsNotNull(effect, "player camera must have the effect");
            Assert.AreSame(rig.Screen, effect.Screen, "effect must use the rig's tube");
            Assert.IsTrue(effect.TicksScreen, "main camera ticks its own tube");
        }

        [UnityTest]
        public IEnumerator TheMenuCameraShowsOnlyOnTheMenu()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;

            Assert.IsNotNull(game.MenuCamera, "MenuCamera must be created");
            Assert.IsFalse(game.MenuCamera.enabled, "menu camera must stay disabled during gameplay");

            var effect = game.MenuCamera.GetComponent<RetroIndustrialCameraEffect>();
            Assert.IsNotNull(effect, "menu camera must have the effect");
            Assert.AreEqual(CrtProfile.Full, effect.Profile, "menu gets the full CRT tube");
        }

        [UnityTest]
        public IEnumerator TheMapPreviewUsesTheDegradedProfile()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;

            Assert.IsNotNull(game.Preview, "preview map must exist");
            var effect = game.Preview.Camera.GetComponent<RetroIndustrialCameraEffect>();
            Assert.IsNotNull(effect, "map camera must have the effect");
            Assert.AreEqual(CrtProfile.Degraded, effect.Profile, "map uses the clean degraded channel");
            Assert.AreEqual(0f, effect.ScanlineDarkness, 1e-5f, "map must have no scanlines");
            Assert.AreEqual(0.02f, effect.Curvature, 1e-4f, "map has minimal curvature");
        }

        [UnityTest]
        public IEnumerator APlayerGoingDownDarkensOnlyThatHalf()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;

            PlayerRig down = game.Players[0];
            PlayerRig other = game.Players[1];

            // In PlayMode SetUpFixture, CrtScreen.Enabled was set to false.
            // Turn it on temporarily to test the collapse state machine trigger.
            CrtScreen.Enabled = true;
            try
            {
                down.Screen.Clear();
                other.Screen.Clear();

                game.OnPlayerDown(down, "測試");

                Assert.AreEqual(CrtPowerPhase.Collapse, down.Screen.Phase, "down player's tube must begin collapse");
                Assert.AreEqual(CrtPowerPhase.On, other.Screen.Phase, "teammate's tube must stay on");
            }
            finally
            {
                CrtScreen.Enabled = false;
            }
        }
    }
}
