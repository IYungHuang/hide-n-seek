using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class RetroIndustrialPostProcessTests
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

        [UnityTest]
        public IEnumerator PlayerCameraHasRetroIndustrialCameraEffect()
        {
            yield return Load(1);

            PlayerRig rig = Object.FindObjectOfType<PlayerRig>();
            Assert.NotNull(rig, "PlayerRig should exist in scene");
            Assert.NotNull(rig.Camera, "PlayerRig Camera should exist");

            RetroIndustrialCameraEffect effect = rig.Camera.GetComponent<RetroIndustrialCameraEffect>();
            Assert.NotNull(effect, "Player Camera should have RetroIndustrialCameraEffect component attached");
            Assert.AreSame(effect, rig.PostProcess, "PlayerRig.PostProcess reference should match Camera component");

            Assert.Greater(effect.Distortion, 0f, "CRT distortion should be positive for subtle curvature");
            Assert.Greater(effect.ChromaticAberration, 0f, "Chromatic aberration should be active");
            Assert.Greater(effect.ScanlineIntensity, 0f, "Scanlines should be active");
            Assert.Greater(effect.VignetteIntensity, 0f, "Vignette should be active");
        }

        [UnityTest]
        public IEnumerator TwoPlayerSplitScreenBothHaveCameraEffects()
        {
            yield return Load(2);

            PlayerRig[] rigs = Object.FindObjectsOfType<PlayerRig>();
            Assert.AreEqual(2, rigs.Length, "Should have 2 PlayerRigs in split-screen mode");

            foreach (PlayerRig rig in rigs)
            {
                Assert.NotNull(rig.Camera, $"Player {rig.Id} must have camera");
                RetroIndustrialCameraEffect effect = rig.Camera.GetComponent<RetroIndustrialCameraEffect>();
                Assert.NotNull(effect, $"Player {rig.Id} camera must have RetroIndustrialCameraEffect");
                Assert.AreSame(effect, rig.PostProcess);
            }
        }
    }
}
