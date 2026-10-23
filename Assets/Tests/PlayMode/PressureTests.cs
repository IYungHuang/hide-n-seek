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

            Assert.AreEqual(8f, pressure.SafeSeconds);

            for (int i = 0; i < 60 * 7 + 30; i++)
            {
                yield return null;
            }

            Assert.IsFalse(pressure.IsOverstay, "7.5 s in: still safe");
            Assert.Greater(pressure.CurrentRoomTime, 7f);

            for (int i = 0; i < 60 * 1; i++)
            {
                yield return null;
            }

            Assert.IsTrue(pressure.IsOverstay, "8.5 s in: the spikes are up");
        }
    }
}
