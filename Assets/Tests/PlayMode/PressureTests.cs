using System.Collections;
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

            Assert.AreEqual(16f, pressure.SafeSeconds, "each room allows 16 s (D-041)");

            for (int i = 0; i < 60 * 15 + 30; i++)
            {
                yield return null;
            }

            Assert.IsFalse(pressure.IsOverstay, "15.5 s in: still safe");
            Assert.Greater(pressure.CurrentRoomTime, 15f);

            for (int i = 0; i < 60 * 1; i++)
            {
                yield return null;
            }

            Assert.IsTrue(pressure.IsOverstay, "16.5 s in: the spikes are up");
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
    }
}
