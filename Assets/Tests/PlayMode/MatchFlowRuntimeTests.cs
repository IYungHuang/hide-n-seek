using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class MatchFlowRuntimeTests
    {
        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.SkipMenu = true;
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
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

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator WithTheMenuSkippedTheGameStartsPlayingAtOnce()
        {
            yield return Load(2, true);
            GrayboxGame game = GrayboxGame.Instance;
            Assert.AreEqual(MatchPhase.Playing, game.Flow.Phase);
            Assert.AreEqual(2, game.Players.Count);
            Assert.IsTrue(game.IsSimulationRunning);
            Assert.IsTrue(game.Players[0].Camera.enabled);
            Assert.IsFalse(game.Preview.Camera.enabled);
        }

        [UnityTest]
        public IEnumerator TheMenuShowsTheMazeAndBuildsNothingUntilAModeIsChosen()
        {
            yield return Load(1, false);
            GrayboxGame game = GrayboxGame.Instance;
            Assert.AreEqual(MatchPhase.ModeSelect, game.Flow.Phase);
            Assert.AreEqual(0, game.Players.Count);
            Assert.AreEqual(0, Object.FindObjectsOfType<OniController>().Length);
            Assert.IsTrue(game.Preview.Camera.enabled, "the maze is shown behind the menu");
            Assert.IsFalse(game.IsSimulationRunning);
        }

        [UnityTest]
        public IEnumerator NothingMovesBeforeEveryoneIsReady()
        {
            yield return Load(1, false);
            GrayboxGame game = GrayboxGame.Instance;
            game.SelectPlayers(2);

            Assert.AreEqual(MatchPhase.MapPreview, game.Flow.Phase);
            Assert.AreEqual(2, game.Players.Count, "choosing two players builds two rigs");
            Assert.IsTrue(game.Preview.Camera.enabled);
            foreach (PlayerRig rig in game.Players)
            {
                Assert.IsFalse(rig.Camera.enabled, "the map covers the whole screen");
            }

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            Assert.Greater(onis.Length, 0);
            Vector3[] before = new Vector3[onis.Length];
            for (int i = 0; i < onis.Length; i++)
            {
                before[i] = onis[i].transform.position;
            }

            Time.captureFramerate = 60;
            yield return Frames(300);

            for (int i = 0; i < onis.Length; i++)
            {
                Assert.AreEqual(0f, Vector3.Distance(before[i], onis[i].transform.position), 0.001f, "oni " + i + " waits");
            }

            foreach (PlayerRig rig in game.Players)
            {
                Assert.AreEqual(0f, rig.Pressure.CurrentRoomTime, 0.001f, "no room timer before the match");
            }

            Assert.IsFalse(game.IsSimulationRunning);
        }

        [UnityTest]
        public IEnumerator TwoPlayerStartNeedsBothReady()
        {
            yield return Load(1, false);
            GrayboxGame game = GrayboxGame.Instance;
            game.SelectPlayers(2);

            game.SetReady(0, true);
            Time.captureFramerate = 60;
            yield return Frames(300);
            Assert.AreEqual(MatchPhase.MapPreview, game.Flow.Phase, "still waiting for player 2");

            game.SetReady(1, true);
            Assert.AreEqual(MatchPhase.Playing, game.Flow.Phase);
            Assert.IsTrue(game.IsSimulationRunning);
            Assert.IsFalse(game.Preview.Camera.enabled);
            foreach (PlayerRig rig in game.Players)
            {
                Assert.IsTrue(rig.Camera.enabled, "back inside the maze");
            }
        }

        [UnityTest]
        public IEnumerator WithoutAGamepadPlayerTwoIsToldAndTheMatchDoesNotStartOnItsOwn()
        {
            yield return Load(1, false);
            GrayboxGame game = GrayboxGame.Instance;
            game.SelectPlayers(2);
            MatchController controller = Object.FindObjectOfType<MatchController>();
            yield return null;

            Assert.IsFalse(string.IsNullOrEmpty(controller.Hint), "asks for a gamepad");
            game.SetReady(0, true);
            yield return Frames(30);
            Assert.AreEqual(MatchPhase.MapPreview, game.Flow.Phase);
        }

        [UnityTest]
        public IEnumerator ASinglePlayerStartsWithOneReady()
        {
            yield return Load(1, false);
            GrayboxGame game = GrayboxGame.Instance;
            game.SelectPlayers(1);
            Assert.AreEqual(MatchPhase.MapPreview, game.Flow.Phase);
            Assert.AreEqual(1, game.Players.Count);
            game.SetReady(0, true);
            Assert.AreEqual(MatchPhase.Playing, game.Flow.Phase);
            Assert.AreEqual(new Rect(0f, 0f, 1f, 1f), game.Players[0].Camera.rect);
        }

        [UnityTest]
        public IEnumerator TheResultGradesTheCoopOutcomeAndFreezesTheMatch()
        {
            yield return Load(2, true);
            GrayboxGame game = GrayboxGame.Instance;

            game.PlayerEscaped(game.Players[0]);
            game.PlayerEscaped(game.Players[1]);
            Assert.AreEqual(MatchPhase.Intermission, game.Flow.Phase, "a cleared floor opens the intermission room");
            Assert.AreEqual("PERFECT — both escaped", game.Message);
            Assert.IsFalse(game.IsSimulationRunning);

            game.ResetRound();
            game.PlayerEscaped(game.Players[0]);
            game.OnPlayerDown(game.Players[1], "test");
            Assert.AreEqual("ONE ESCAPED — the team made it out", game.Message);

            game.ResetRound();
            game.OnPlayerDown(game.Players[0], "test");
            game.OnPlayerDown(game.Players[1], "test");
            Assert.AreEqual("BOTH CAUGHT — resetting...", game.Message);
            Assert.AreEqual(MatchPhase.Over, game.Flow.Phase);
        }

        [UnityTest]
        public IEnumerator RestartReturnsToTheMapPreviewAndResetsBothPlayers()
        {
            yield return Load(1, false);
            GrayboxGame game = GrayboxGame.Instance;
            game.SelectPlayers(2);
            game.SetReady(0, true);
            game.SetReady(1, true);
            PlayerRig a = game.Players[0];
            PlayerRig b = game.Players[1];
            Vector3 spawnA = a.Spawn;
            Vector3 spawnB = b.Spawn;

            game.OnPlayerDown(a, "test");
            game.PlayerEscaped(b);
            Assert.AreEqual(MatchPhase.Intermission, game.Flow.Phase);

            // Replaying from the intermission takes no perk and goes back to the same floor's preview.
            game.ResetRound();
            yield return null;

            Assert.AreEqual(MatchPhase.MapPreview, game.Flow.Phase);
            Assert.IsFalse(game.Flow.ReadyOf(0));
            Assert.IsFalse(game.Flow.ReadyOf(1));
            Assert.IsFalse(game.RoundOver);
            Assert.AreEqual(PlayerStatus.Alive, a.Status);
            Assert.AreEqual(PlayerStatus.Alive, b.Status);
            Assert.AreEqual(0f, Vector3.Distance(spawnA, a.transform.position), 0.1f);
            Assert.AreEqual(0f, Vector3.Distance(spawnB, b.transform.position), 0.1f);
            Assert.IsTrue(game.Preview.Camera.enabled, "the map is back");
            Assert.IsFalse(a.Camera.enabled);
            Assert.IsFalse(b.GodView.Camera.enabled);
            Assert.IsFalse(game.IsSimulationRunning);
        }

        [UnityTest]
        public IEnumerator PausingFreezesBothPlayersAndTheOni()
        {
            yield return Load(2, true);
            GrayboxGame game = GrayboxGame.Instance;
            ScriptedPlayerInput[] inputs = new ScriptedPlayerInput[2];
            for (int i = 0; i < 2; i++)
            {
                inputs[i] = new ScriptedPlayerInput();
                inputs[i].Current.MoveY = 1f;
                game.Players[i].Controller.InputSource = inputs[i];
            }

            Time.captureFramerate = 60;
            yield return Frames(10);
            game.TogglePause();

            OniController oni = Object.FindObjectOfType<OniController>();
            Vector3 a = game.Players[0].transform.position;
            Vector3 b = game.Players[1].transform.position;
            Vector3 o = oni.transform.position;
            yield return Frames(60);

            Assert.AreEqual(0f, Vector3.Distance(a, game.Players[0].transform.position), 0.01f);
            Assert.AreEqual(0f, Vector3.Distance(b, game.Players[1].transform.position), 0.01f);
            Assert.AreEqual(0f, Vector3.Distance(o, oni.transform.position), 0.01f);
        }

        [UnityTest]
        public IEnumerator SinglePlayerStillResetsByItselfAndStaysInPlay()
        {
            yield return Load(1, true);
            GrayboxGame game = GrayboxGame.Instance;
            Time.captureFramerate = 60;
            game.OnPlayerDown("test");
            Assert.IsTrue(game.RoundOver);
            Assert.AreEqual(MatchPhase.Playing, game.Flow.Phase, "single-player has no result screen");

            yield return Frames(60 * 3);
            Assert.IsFalse(game.RoundOver, "reset by itself after 2 s");
            Assert.IsTrue(game.IsSimulationRunning);
        }

        [UnityTest]
        public IEnumerator PrepareFloorPreviewFreezesSimulationAndDoesNotAdvancePressure()
        {
            yield return Load(1, false);
            GrayboxGame game = GrayboxGame.Instance;
            game.SelectPlayers(1);
            game.SetReady(0, true);
            Assert.AreEqual(MatchPhase.Playing, game.Flow.Phase);
            Assert.IsTrue(game.IsSimulationRunning);

            // Simulate progressing to next floor / restarting floor preview
            game.PrepareFloorPreview();
            Assert.IsTrue(game.Preview.Camera.enabled);
            Assert.IsFalse(game.IsSimulationRunning, "simulation must be frozen during floor preview");
            Assert.IsFalse(game.IsPlaying, "must not be playing while preview is up");
            Assert.AreEqual(0f, game.Players[0].Pressure.CurrentRoomTime, 0.001f);

            Time.captureFramerate = 60;
            yield return Frames(120);

            Assert.AreEqual(0f, game.Players[0].Pressure.CurrentRoomTime, 0.001f, "room pressure seconds must not tick during map preview");
            Assert.IsFalse(game.IsSimulationRunning);
        }
    }
}
