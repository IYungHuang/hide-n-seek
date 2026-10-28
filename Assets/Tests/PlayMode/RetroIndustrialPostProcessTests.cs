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

            Assert.Greater(effect.Curvature, 0f, "CRT spherical curvature should be active for convex glass effect");
            Assert.Greater(effect.PhosphorMask, 0f, "RGB phosphor aperture mask should be active");
            Assert.Greater(effect.ScanlineDarkness, 0f, "Scanlines beam gap should be active");
            Assert.Greater(effect.Vignette, 0f, "Tube vignette should be active");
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

        [UnityTest]
        public IEnumerator GlitchBurstCanBeTriggeredProgrammatically()
        {
            yield return Load(1);

            PlayerRig rig = Object.FindObjectOfType<PlayerRig>();
            RetroIndustrialCameraEffect effect = rig.Camera.GetComponent<RetroIndustrialCameraEffect>();
            Assert.NotNull(effect);

            Assert.Greater(effect.GlitchIntensity, 0f, "Glitch intensity should be greater than zero");
            Assert.DoesNotThrow(() => effect.TriggerGlitchBurst(0.85f, 0.2f), "TriggerGlitchBurst should execute without error");
        }
    }
}
