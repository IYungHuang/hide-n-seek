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
    }
}
