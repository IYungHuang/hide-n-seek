using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class TerminalMenuPlayTests
    {
        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PlayerCount = 1;
        }

        [Test]
        public void MenuLabelsUseOnlyGlyphsTheFontHas()
        {
            Assert.AreEqual("", TtfGlyphs.Missing(string.Join("", MatchController.MenuLabels)));
        }

        [UnityTest]
        public IEnumerator TheHomePageEntriesWork()
        {
            GrayboxBootstrap.SkipMenu = false;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
            GrayboxGame game = GrayboxGame.Instance;
            MatchController match = Object.FindObjectOfType<MatchController>();
            Assert.AreEqual(MatchPhase.ModeSelect, game.Flow.Phase);

            var before = game.Run.Difficulty;
            match.ActivateMenu(2);
            Assert.AreNotSame(before, game.Run.Difficulty, "the difficulty row cycles it");

            match.ActivateMenu(0);
            Assert.AreEqual(MatchPhase.MapPreview, game.Flow.Phase);
            Assert.AreEqual(1, game.Flow.PlayerCount);
        }
    }
}
