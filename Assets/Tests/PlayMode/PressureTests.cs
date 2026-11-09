using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;

namespace HideNSeek.Tests
{
    public class PressureTests
    {
        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        [UnityTest]
        public IEnumerator ARoomAllowsEightSecondsBeforeTheSpikesRise()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            PlayerPressure pressure = Object.FindObjectOfType<PlayerPressure>();
            PlayerController player = Object.FindObjectOfType<PlayerController>();
            player.InputSource = new ScriptedPlayerInput();
            Time.captureFramerate = 60;

            Assert.AreEqual(20f, pressure.SafeSeconds, "each room allows 20 s (D-041; 16 s until 2026-11-09)");

            for (int i = 0; i < 60 * 19 + 30; i++)
            {
                yield return null;
            }

            Assert.IsFalse(pressure.IsOverstay, "19.5 s in: still safe");
            Assert.Greater(pressure.CurrentRoomTime, 19f);

            for (int i = 0; i < 60 * 1; i++)
            {
                yield return null;
            }

            Assert.IsTrue(pressure.IsOverstay, "20.5 s in: the spikes are up");
        }

        [UnityTest]
        public IEnumerator WhenPlayerIsOffGroundSpikesDoNotDealDamage()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            PlayerPressure pressure = Object.FindObjectOfType<PlayerPressure>();
            PlayerHealth health = Object.FindObjectOfType<PlayerHealth>();
            PlayerController player = Object.FindObjectOfType<PlayerController>();
            player.InputSource = new ScriptedPlayerInput();

            // Place a raised prop underneath the player
            GameObject prop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prop.name = "Prop_Crate";
            prop.transform.position = new Vector3(player.transform.position.x, 0.5f, player.transform.position.z);
            prop.transform.localScale = new Vector3(2f, 1f, 2f);
            Physics.SyncTransforms();

            // Teleport player onto the raised prop (y = 1.05m)
            player.Teleport(new Vector3(player.transform.position.x, 1.05f, player.transform.position.z));
            yield return null;
            yield return null;

            health.ResetHealth();
            int maxHp = health.MaxHealth;

            pressure.SetSafeSeconds(0.1f);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(pressure.IsOverstay, "Spikes are raised");
            Assert.IsFalse(pressure.IsStandingOnSpikeFloor, "Player on prop is not on spike floor");

            yield return new WaitForSeconds(pressure.DamageInterval + 0.3f);

            Assert.AreEqual(maxHp, health.CurrentHealth, "Player above ground does not take spike damage");

            Object.Destroy(prop);
        }

        [UnityTest]
        public IEnumerator PressureRestartsAfterSpikeCycleCompletes()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            PlayerPressure pressure = Object.FindObjectOfType<PlayerPressure>();
            PlayerController player = Object.FindObjectOfType<PlayerController>();
            player.InputSource = new ScriptedPlayerInput();
            Time.captureFramerate = 60;

            pressure.SetSafeSeconds(0.5f);

            // Advance 0.6s (36 frames) -> spikes rise
            for (int i = 0; i < 36; i++) yield return null;
            Assert.IsTrue(pressure.IsOverstay, "Spikes triggered first time");

            // Advance RaisedSeconds (2.0s = 120 frames) + 15 frames -> spikes retract and cycle restarts
            for (int i = 0; i < 135; i++) yield return null;
            Assert.IsFalse(pressure.IsOverstay, "Spikes retracted after raised phase");
            Assert.NotNull(pressure.CurrentRoom, "CurrentRoom is still tracked");
            Assert.Greater(pressure.CurrentRoomTime, 0f, "Timer restarted counting from 0");
            Assert.Less(pressure.CurrentRoomTime, pressure.SafeSeconds + 0.1f, "Timer is actively counting safe time");
        }

        [UnityTest]
        public IEnumerator DoorwayBoundaryExitDoesNotLeaveCurrentRoomNull()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            PlayerPressure pressure = Object.FindObjectOfType<PlayerPressure>();
            Assert.NotNull(pressure.CurrentRoom, "Initial room is set");
            Room initial = pressure.CurrentRoom;

            // Simulate dropped or spurious trigger exit event
            pressure.ExitRoom(initial);
            yield return null;

            Assert.NotNull(pressure.CurrentRoom, "CurrentRoom self-heals and is never null while inside the maze");
            Assert.AreEqual(initial, pressure.CurrentRoom);
        }

        [UnityTest]
        public IEnumerator AnAdjustmentMovesTheRiseAndEndsWithTheRound()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            PlayerPressure pressure = Object.FindObjectOfType<PlayerPressure>();
            object source = new object();
            float start = Time.time;
            while (Time.time - start < 0.5f)
            {
                yield return null;
            }

            pressure.AdjustTiming(source, -19.9f);
            Assert.AreEqual(0.1f, pressure.SafeSeconds, 1e-3f);
            yield return null;
            yield return null;
            Assert.IsTrue(pressure.IsOverstay, "the clock was already past the shorter wait");

            pressure.ClearTiming(source);
            Assert.AreEqual(20f, pressure.SafeSeconds, 1e-3f);

            pressure.AdjustTiming(source, 5f);
            GrayboxGame.Instance.ResetRound();
            yield return null;
            Assert.AreEqual(20f, pressure.SafeSeconds, 1e-3f, "it ends with the round");
        }

        [UnityTest]
        public IEnumerator ATakenCardKeepsItsSecondsAcrossARoundReset()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
            GrayboxGame game = GrayboxGame.Instance;
            PlayerPressure pressure = game.Players[0].Pressure;
            game.Run.ActiveCards.Add(new CardDefinition("Test", "t", "", CardEffectKind.SpikeSafeBonus, bonusValue: 1.5f));

            game.ResetRound();
            yield return null;
            Assert.AreEqual(21.5f, pressure.SafeSeconds, 1e-3f);
        }
    }
}
