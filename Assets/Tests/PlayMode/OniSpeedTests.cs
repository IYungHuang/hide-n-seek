using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;

namespace HideNSeek.Tests
{
    public class OniSpeedTests
    {
        [UnityTest]
        public IEnumerator TheOniIsTenPercentSlowerAndNeverOutrunsAPlayerWhoIsRunning()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            PlayerController player = Object.FindObjectOfType<PlayerController>();
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                Assert.AreEqual(2.52f, oni.PatrolSpeed, 0.01f, "patrol, 10% under the old 2.8");
                Assert.AreEqual(3.24f, oni.InvestigateSpeed, 0.01f, "investigate, 10% under the old 3.6");
                Assert.AreEqual(4.59f, oni.ChaseSpeed, 0.01f, "chase, 10% under the old 5.1");

                Assert.LessOrEqual(oni.ChaseSpeed, player.RunSpeed, "a player who keeps running is not caught up with");
                Assert.Less(oni.ChaseSpeed, player.SprintSpeed, "and a sprint pulls away");
            }
        }
    }
}
