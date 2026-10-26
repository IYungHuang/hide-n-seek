using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class CoopPlayersTests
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

            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        [UnityTest]
        public IEnumerator SinglePlayerStillHasOneRigAndTheOldShortcuts()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;

            Assert.AreEqual(1, game.Players.Count);
            Assert.AreSame(game.Players[0].Controller, game.Player);
            Assert.AreSame(game.Players[0].Health, game.Health);
            Assert.AreSame(game.Players[0].Pressure, game.Pressure);
            Assert.AreEqual(PlayerStatus.Alive, game.Players[0].Status);
        }

        [UnityTest]
        public IEnumerator TwoPlayerModeBuildsTwoRigsSpawnedSideBySide()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;

            Assert.AreEqual(2, game.Players.Count);
            PlayerRig a = game.Players[0];
            PlayerRig b = game.Players[1];
            Assert.AreEqual(3f, Flat(a.transform.position, b.transform.position), 0.1f, "1.5 m either side of the start");
            Assert.AreSame(game.Map.Nearest(a.transform.position), game.Map.Nearest(b.transform.position));
            Assert.AreNotSame(a.Health, b.Health);
            Assert.AreNotSame(a.Pressure, b.Pressure);
            Assert.AreNotSame(a.Stamina, b.Stamina);
            Assert.AreEqual(0, a.Id);
            Assert.AreEqual(1, b.Id);
        }

        [UnityTest]
        public IEnumerator OnePlayersDamageAndRoomDoNotTouchTheOther()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig a = game.Players[0];
            PlayerRig b = game.Players[1];

            a.Health.TakeDamage(1, "test");
            a.Stamina.ApplyInjury("test");
            Assert.AreEqual(b.Health.MaxHealth, b.Health.CurrentHealth);
            Assert.AreEqual(0, b.Stamina.InjuryCount);

            // A neighbouring room: the far corner holds the exit, which would let player 2 escape.
            Room start = game.Map.Nearest(a.transform.position);
            Room far = null;
            foreach (Door door in game.Map.Doors)
            {
                if (game.Map.Get(door.RoomA) == start)
                {
                    far = game.Map.Get(door.RoomB);
                    break;
                }
                else if (game.Map.Get(door.RoomB) == start)
                {
                    far = game.Map.Get(door.RoomA);
                    break;
                }
            }

            Assert.IsNotNull(far);
            b.Controller.Teleport(far.Center + Vector3.up * 0.1f);
            for (int i = 0; i < 5; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.AreNotSame(a.Pressure.CurrentRoom, b.Pressure.CurrentRoom, "each player has their own room timer");
            Assert.IsNotNull(a.Pressure.CurrentRoom, "player 1 is in a room");
            Assert.IsNotNull(b.Pressure.CurrentRoom, "player 2 is in a room");
        }

        [UnityTest]
        public IEnumerator AnOutPlayerCannotMoveOrTriggerRoomsOrBlockDoors()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig b = game.Players[1];
            ScriptedPlayerInput input = new ScriptedPlayerInput();
            b.Controller.InputSource = input;
            yield return null;
            Assert.IsNotNull(b.Pressure.CurrentRoom, "alive players are in a room");

            b.SetOut();
            Vector3 before = b.transform.position;
            input.Current.MoveY = 1f;
            for (int i = 0; i < 30; i++)
            {
                yield return null;
            }

            Assert.AreEqual(PlayerStatus.Out, b.Status);
            Assert.AreEqual(0f, Flat(before, b.transform.position), 0.01f, "does not move");
            Assert.IsNull(b.Pressure.CurrentRoom, "no room timer or spikes for the out player");
            Assert.IsFalse(b.Controller.IsMoving);
            foreach (Door door in game.Map.Doors)
            {
                Assert.IsFalse(door.Bodies.Contains(b.Controller), "an out player is not a body doors push against");
                Assert.IsTrue(door.Bodies.Contains(game.Players[0].Controller));
            }
        }

        [UnityTest]
        public IEnumerator BothPlayersCaughtEndsTheRoundOnceAsAFailure()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig a = game.Players[0];
            PlayerRig b = game.Players[1];
            a.Health.InvulnerabilitySeconds = 0f;

            for (int i = 0; i < a.Health.MaxHealth; i++)
            {
                a.Health.TakeDamage(1, "test");
            }

            Assert.AreEqual(PlayerStatus.Out, a.Status);
            Assert.IsFalse(game.RoundOver, "the other player is still in the maze");

            game.OnPlayerDown(b, "test");
            game.OnPlayerDown(b, "again");
            Assert.IsTrue(game.RoundOver);
            Assert.AreEqual(CoopOutcome.Failed, game.Round.Outcome);
        }

        [UnityTest]
        public IEnumerator BothEscapingIsPerfect()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            game.PlayerEscaped(game.Players[0]);
            Assert.IsFalse(game.RoundOver);
            Assert.AreEqual(PlayerStatus.Escaped, game.Players[0].Status);
            game.PlayerEscaped(game.Players[1]);
            Assert.IsTrue(game.RoundOver);
            Assert.AreEqual(CoopOutcome.Perfect, game.Round.Outcome);
        }

        [UnityTest]
        public IEnumerator OneEscapeAndOneOutIsASuccessInEitherOrder()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            game.OnPlayerDown(game.Players[0], "test");
            game.PlayerEscaped(game.Players[1]);
            Assert.AreEqual(CoopOutcome.Success, game.Round.Outcome);
            game.ResetRound();

            game.PlayerEscaped(game.Players[1]);
            game.OnPlayerDown(game.Players[0], "test");
            Assert.AreEqual(CoopOutcome.Success, game.Round.Outcome);
        }

        [UnityTest]
        public IEnumerator SinglePlayerMessagesAreUnchanged()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            game.OnPlayerDown("test");
            Assert.IsTrue(game.RoundOver);
            Assert.IsTrue(game.Message.StartsWith("CAUGHT by test"));

            game.ResetRound();
            game.Win();
            Assert.IsTrue(game.Message.Contains("CLEARED") || game.Message.Contains("ESCAPED"));
        }

        [UnityTest]
        public IEnumerator ResetRoundRestoresBothPlayers()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig a = game.Players[0];
            PlayerRig b = game.Players[1];
            Vector3 spawnA = a.transform.position;
            Vector3 spawnB = b.transform.position;

            a.Health.InvulnerabilitySeconds = 0f;
            a.Health.TakeDamage(1, "test");
            game.OnPlayerDown(a, "test");
            game.PlayerEscaped(b);
            Assert.IsTrue(game.RoundOver);

            game.ResetRound();
            yield return null;
            Assert.IsFalse(game.RoundOver);
            Assert.AreEqual(2, game.Round.AliveCount);
            Assert.AreEqual(PlayerStatus.Alive, a.Status);
            Assert.AreEqual(PlayerStatus.Alive, b.Status);
            Assert.AreEqual(a.Health.MaxHealth, a.Health.CurrentHealth);
            Assert.AreEqual(0f, Flat(spawnA, a.transform.position), 0.05f);
            Assert.AreEqual(0f, Flat(spawnB, b.transform.position), 0.05f);
            foreach (Door door in game.Map.Doors)
            {
                Assert.IsTrue(door.Bodies.Contains(a.Controller) && door.Bodies.Contains(b.Controller));
            }
        }
    }
}
