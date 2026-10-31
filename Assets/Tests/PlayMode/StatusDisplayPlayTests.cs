using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class StatusDisplayPlayTests
    {
        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            PlayerCameraBob.ReduceMotion = false;
            CrtScreen.SimplifiedFx = false;
        }

        private static IEnumerator Load(int players = 1)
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

        [UnityTest]
        public IEnumerator OpensOverAboutATenthOfASecondAndCloses()
        {
            yield return Load();
            StatusDisplay d = GrayboxGame.Instance.Players[0].Readout;
            Assert.IsNotNull(d);

            d.Tick(true, 0.05f);
            Assert.Greater(d.Open, 0f);
            Assert.Less(d.Open, 1f);
            d.Tick(true, 0.1f);
            Assert.AreEqual(1f, d.Open);
            Assert.IsTrue(d.Wanted);
            d.Tick(false, 0.2f);
            Assert.AreEqual(0f, d.Open);
        }

        [UnityTest]
        public IEnumerator ReduceMotionOrSimplifiedSnapsOpen()
        {
            yield return Load();
            StatusDisplay d = GrayboxGame.Instance.Players[0].Readout;

            PlayerCameraBob.ReduceMotion = true;
            d.Tick(true, 0.01f);
            Assert.AreEqual(1f, d.Open);
            d.Tick(false, 0.01f);
            Assert.AreEqual(0f, d.Open);

            PlayerCameraBob.ReduceMotion = false;
            CrtScreen.SimplifiedFx = true;
            d.Tick(true, 0.01f);
            Assert.AreEqual(1f, d.Open);
        }

        [UnityTest]
        public IEnumerator NeverOpensWhenNotActive()
        {
            yield return Load();
            PlayerRig rig = GrayboxGame.Instance.Players[0];
            rig.SetOut();
            rig.Readout.Tick(true, 1f);
            Assert.AreEqual(0f, rig.Readout.Open);
        }

        [UnityTest]
        public IEnumerator NeverOpensWhilePausedOrNotPlaying()
        {
            yield return Load();
            GrayboxGame game = GrayboxGame.Instance;
            StatusDisplay d = game.Players[0].Readout;

            game.TogglePause();
            d.Tick(true, 1f);
            Assert.AreEqual(0f, d.Open, "paused");
            game.TogglePause();

            d.Tick(true, 1f);
            Assert.AreEqual(1f, d.Open, "playing again");

            game.Flow.End();
            d.Tick(true, 1f);
            Assert.AreEqual(0f, d.Open, "not in the Playing phase");
        }

        [UnityTest]
        public IEnumerator NeverOpensWhileGrabbed()
        {
            yield return Load();
            PlayerRig rig = GrayboxGame.Instance.Players[0];
            Assert.IsFalse(rig.Grab.IsBusy);
            rig.Readout.Tick(true, 1f);
            Assert.AreEqual(1f, rig.Readout.Open, "free");

            OniController oni = Object.FindObjectOfType<OniController>();
            GrayboxGame.Instance.Run.MarkGrabbed();
            oni.enabled = true;
            oni.transform.position = rig.transform.position + Vector3.right * 1f + Vector3.up * 0.9f;
            Physics.SyncTransforms();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            Assert.IsTrue(rig.Grab.IsBusy);
            rig.Readout.Tick(true, 1f);
            Assert.AreEqual(0f, rig.Readout.Open);
        }
    }
}
