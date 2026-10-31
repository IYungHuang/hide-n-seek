using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class SinglePlayerDefeatPlayTests
    {
        [TearDown]
        public void TearDown()
        {
            CrtScreen.Enabled = false;
            GrayboxBootstrap.PlayerCount = 1;
        }

        private static IEnumerator Load()
        {
            GrayboxBootstrap.PlayerCount = 1;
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
        public IEnumerator DefeatStopsOnTheResultScreen()
        {
            yield return Load();
            GrayboxGame game = GrayboxGame.Instance;
            int floor = game.Run.CurrentFloor;
            PlayerRig rig = game.Players[0];

            game.OnPlayerDown(rig, "魔王");
            yield return new WaitForSeconds(1f);

            Assert.AreEqual(MatchPhase.Over, game.Flow.Phase);
            Assert.IsTrue(game.RoundOver);
            Assert.AreEqual(floor, game.Run.CurrentFloor);
            Assert.IsFalse(rig.IsActive, "no automatic reset");
            Assert.AreEqual("魔王", game.DefeatCause);
        }

        [UnityTest]
        public IEnumerator TheScreenWaitsForTheTubeToGoDarkBeforeTheResult()
        {
            yield return Load();
            GrayboxGame game = GrayboxGame.Instance;
            CrtScreen.Enabled = true;
            game.OnPlayerDown(game.Players[0], "x");
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(MatchPhase.Playing, game.Flow.Phase, "the collapse and afterglow play first");

            float waited = 0f;
            while (game.Flow.Phase != MatchPhase.Over && waited < 8f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            Assert.AreEqual(MatchPhase.Over, game.Flow.Phase);
        }

        [UnityTest]
        public IEnumerator ConfirmIsIgnoredRightAfterDeath()
        {
            yield return Load();
            GrayboxGame game = GrayboxGame.Instance;
            MatchController match = Object.FindObjectOfType<MatchController>();
            Assert.IsNotNull(match);
            PlayerRig rig = game.Players[0];

            game.OnPlayerDown(rig, "x");
            while (game.Flow.Phase != MatchPhase.Over) yield return null;

            // A key still held from the moment of death arrives as a press on the first frames of the result screen.
            match.HandleOverConfirm(true);
            Assert.AreEqual(MatchPhase.Over, game.Flow.Phase);
            Assert.IsFalse(rig.IsActive);
            yield return new WaitForSeconds(0.1f);
            match.HandleOverConfirm(true);
            Assert.AreEqual(MatchPhase.Over, game.Flow.Phase, "still inside the delay");

            yield return new WaitForSeconds(GrayboxGame.OverInputDelay);
            match.HandleOverConfirm(false);
            Assert.AreEqual(MatchPhase.Over, game.Flow.Phase, "no press, no restart");
            match.HandleOverConfirm(true);
            Assert.AreNotEqual(MatchPhase.Over, game.Flow.Phase);
            Assert.IsTrue(rig.IsActive, "the round was reset");
        }

        [UnityTest]
        public IEnumerator EscGoesBackToTheMenu()
        {
            yield return Load();
            GrayboxGame game = GrayboxGame.Instance;
            game.OnPlayerDown(game.Players[0], "x");
            while (game.Flow.Phase != MatchPhase.Over) yield return null;
            game.BackToMenu();
            Assert.AreNotEqual(MatchPhase.Over, game.Flow.Phase);
        }
    }
}
