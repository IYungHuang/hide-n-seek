using System.Collections;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class PhysicalBodyPlayTests
    {
        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
        }

        private static IEnumerator Load(int players)
        {
            GrayboxBootstrap.PlayerCount = players;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator PlayersAndOnisAreRegisteredPhysicalBodies()
        {
            yield return Load(1);
            Assert.Contains(GrayboxGame.Instance.Player, PhysicalBodies.All.ToList());
            OniController[] onis = Object.FindObjectsOfType<OniController>().Where(o => o.isActiveAndEnabled).ToArray();
            Assert.Greater(onis.Length, 0);
            foreach (OniController oni in onis)
            {
                Assert.Contains(oni, PhysicalBodies.All.ToList());
            }
        }

        [UnityTest]
        public IEnumerator AnImpulseChangesTheCarriedVelocity()
        {
            yield return Load(1);
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            PlayerController player = GrayboxGame.Instance.Player;
            player.InputSource = new ScriptedPlayerInput();
            Assert.AreEqual(0f, player.PlanarVelocity.z, 1e-3f);
            player.TakeImpulse(new Vector3(0f, 0f, 140f), null);
            Assert.AreEqual(2.0f, player.PlanarVelocity.z, 0.01f);
        }

        [UnityTest]
        public IEnumerator AHeldPlayerTakesNoContacts()
        {
            yield return Load(1);
            GrayboxGame.Instance.Run.MarkGrabbed();
            PlayerRig rig = GrayboxGame.Instance.Players[0];
            rig.Controller.InputSource = new ScriptedPlayerInput();
            OniController oni = Object.FindObjectsOfType<OniController>().First(o => o.isActiveAndEnabled);
            foreach (OniController other in Object.FindObjectsOfType<OniController>())
            {
                if (other != oni)
                {
                    other.enabled = false;
                }
            }

            Assert.IsTrue(rig.Controller.TakesContacts);
            Assert.IsTrue(oni.TakesContacts);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            Assert.IsFalse(rig.Controller.TakesContacts);
            Assert.IsFalse(oni.TakesContacts);
        }
    }
}
