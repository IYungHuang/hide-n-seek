using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class FloorLoadAndTransitionPlayTests
    {
        [TearDown]
        public void TearDown()
        {
            if (TapeSwapTransition.CurrentInstance != null)
            {
                TapeSwapTransition.CurrentInstance.HideImmediate();
            }

            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.SkipMenu = true;
            ChapterVisualPreset.ActiveChapter = ChapterThemeId.Chapter1_Archival1965;
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
        }

        private static IEnumerator LoadFloorOneScene()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.SkipMenu = true;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;

            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }
        }

        private static IEnumerator WaitForTransitionToClear(TapeSwapTransition transition, float timeoutSeconds = 3.0f)
        {
            float elapsed = 0f;
            while (transition != null && transition.IsVisible && elapsed < timeoutSeconds)
            {
                yield return null;
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            }
        }

        [UnityTest]
        public IEnumerator FloorTransition_MeasuresLoadLatency_UpdatesChapterPresets_AndClearsTapeSwapCleanly()
        {
            yield return LoadFloorOneScene();

            GrayboxGame game = GrayboxGame.Instance;
            Assert.IsNotNull(game, "GrayboxGame.Instance should exist");
            Assert.IsNotNull(game.Bootstrap, "GrayboxGame.Bootstrap should exist");
            Assert.IsNotNull(game.Run, "GrayboxGame.Run should exist");
            Assert.IsFalse(GrayboxGame.RevealMapInPreview, "RevealMapInPreview must stay false");
            Assert.AreEqual(1, game.Run.CurrentFloor, "Initial boot should be on Floor 1");
            Assert.AreEqual(ChapterThemeId.Chapter1_Archival1965, ChapterVisualPreset.ActiveChapter,
                "Floor 1 should activate Chapter1_Archival1965");

            TapeSwapTransition transition = TapeSwapTransition.Ensure();
            Assert.IsNotNull(transition, "TapeSwapTransition.Ensure() should return an instance");

            // Floor 1 -> Floor 5 (Chapter 2: 1978 Cold War)
            transition.BeginTransition(1, 5);
            Assert.IsTrue(transition.IsVisible, "TapeSwapTransition should be visible during Floor 5 rebuild");

            game.Run.Reset(game.Run.MasterSeed);
            Assert.IsTrue(game.Run.StartAtFloor(5), "Run.StartAtFloor(5) should succeed");
            game.Bootstrap.RebuildFloor(game.Run.CurrentFloorState);
            transition.CompleteTransition();

            Debug.Log("[FloorLoadProfile] Floor 1 -> 5 rebuild: "
                + (transition.LastLoadDurationSeconds * 1000f).ToString("F1") + " ms");

            Assert.GreaterOrEqual(transition.LastLoadDurationSeconds, 0f, "Load duration should be non-negative");
            Assert.AreEqual(5, game.Run.CurrentFloor, "Run.CurrentFloor should now be 5");
            Assert.AreEqual(ChapterThemeId.Chapter2_ColdWar1978, ChapterVisualPreset.ActiveChapter,
                "Floor 5 should activate Chapter2_ColdWar1978");

            yield return WaitForTransitionToClear(transition);
            Assert.IsFalse(transition.IsVisible, "TapeSwapTransition should clear cleanly after Floor 5 transition");

            // Floor 5 -> Floor 10 (Chapter 4: Infernal Abyss)
            transition.BeginTransition(5, 10);
            Assert.IsTrue(transition.IsVisible, "TapeSwapTransition should be visible during Floor 10 rebuild");

            game.Run.Reset(game.Run.MasterSeed);
            Assert.IsTrue(game.Run.StartAtFloor(10), "Run.StartAtFloor(10) should succeed");
            game.Bootstrap.RebuildFloor(game.Run.CurrentFloorState);
            transition.CompleteTransition();

            Debug.Log("[FloorLoadProfile] Floor 5 -> 10 rebuild: "
                + (transition.LastLoadDurationSeconds * 1000f).ToString("F1") + " ms");

            Assert.GreaterOrEqual(transition.LastLoadDurationSeconds, 0f, "Load duration should be non-negative");
            Assert.AreEqual(10, game.Run.CurrentFloor, "Run.CurrentFloor should now be 10");
            Assert.AreEqual(ChapterThemeId.Chapter4_InfernalAbyss, ChapterVisualPreset.ActiveChapter,
                "Floor 10 should activate Chapter4_InfernalAbyss");

            yield return WaitForTransitionToClear(transition);
            Assert.IsFalse(transition.IsVisible, "Zero stuck overlay after Floor 10 transition");
        }

        [Test]
        public void ChapterVisualPreset_ForFloor_MatchesAllTwelveFloors_AndPreservesCh1Grain()
        {
            for (int floor = 1; floor <= 12; floor++)
            {
                ChapterThemeId expected = floor <= 3
                    ? ChapterThemeId.Chapter1_Archival1965
                    : floor <= 5
                        ? ChapterThemeId.Chapter2_ColdWar1978
                        : floor <= 8
                            ? ChapterThemeId.Chapter3_ModernContainment
                            : ChapterThemeId.Chapter4_InfernalAbyss;

                ChapterThemeId actual = ChapterVisualPreset.ForFloor(floor);
                Assert.AreEqual(expected, actual, "ChapterVisualPreset.ForFloor mismatch at floor " + floor);

                FloorDescentProfile descent = FloorDescentProfile.ForFloor(floor);
                Assert.AreEqual(descent.VisualChapterIndex + 1, (int)actual,
                    "ChapterVisualPreset.ForFloor must stay aligned with FloorDescentProfile.VisualChapterIndex at floor " + floor);
            }

            foreach (ChapterThemeId chapter in new[]
            {
                ChapterThemeId.Chapter1_Archival1965,
                ChapterThemeId.Chapter2_ColdWar1978,
                ChapterThemeId.Chapter3_ModernContainment,
                ChapterThemeId.Chapter4_InfernalAbyss
            })
            {
                ChapterVisualProfile profile = ChapterVisualPreset.For(chapter);
                Assert.IsFalse(string.IsNullOrEmpty(profile.TapeLabel), chapter + " TapeLabel must not be empty");
                Assert.IsFalse(string.IsNullOrEmpty(profile.EraSubtitle), chapter + " EraSubtitle must not be empty");
            }

            // Verify locked Chapter 1 (1965) archival grain, scanline, and lighting baseline
            ChapterVisualProfile ch1 = ChapterVisualPreset.For(ChapterThemeId.Chapter1_Archival1965);
            Assert.AreEqual(0.032f, ch1.FilmGrain, 1e-5f, "Ch1 FilmGrain locked");
            Assert.AreEqual(0.22f, ch1.ScanlineDarkness, 1e-5f, "Ch1 ScanlineDarkness locked");
            Assert.AreEqual(0.14f, ch1.PhosphorMask, 1e-5f, "Ch1 PhosphorMask locked");
            Assert.AreEqual(0.24f, ch1.AmbientLight.r, 1e-5f, "Ch1 AmbientLight.r locked");
            Assert.AreEqual(0.26f, ch1.AmbientLight.g, 1e-5f, "Ch1 AmbientLight.g locked");
            Assert.AreEqual(0.24f, ch1.AmbientLight.b, 1e-5f, "Ch1 AmbientLight.b locked");
            Assert.AreEqual(1.11f, ch1.Contrast, 1e-5f, "Ch1 Contrast locked");
            Assert.AreEqual(0.68f, ch1.Saturation, 1e-5f, "Ch1 Saturation locked");
            Assert.AreEqual(1.02f, ch1.BloomThreshold, 1e-5f, "Ch1 BloomThreshold locked");
            Assert.AreEqual(0.36f, ch1.BloomIntensity, 1e-5f, "Ch1 BloomIntensity locked");
            Assert.IsFalse(GrayboxGame.RevealMapInPreview, "RevealMapInPreview must stay false");
        }
    }
}
