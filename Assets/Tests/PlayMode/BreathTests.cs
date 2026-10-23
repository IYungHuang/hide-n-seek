using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;
using HideNSeek.Core;

namespace HideNSeek.Tests
{
    public class BreathTests
    {
        private OniController[] onis;
        private GameObject playerObject;

        private IEnumerator Setup()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            onis = Object.FindObjectsOfType<OniController>();
            PlayerController player = Object.FindObjectOfType<PlayerController>();
            playerObject = player.gameObject;
            Object.FindObjectOfType<PlayerPressure>().SafeSeconds = 1000000f;
            player.InputSource = new ScriptedPlayerInput();
            player.Teleport(new Vector3(1000f, 0.1f, 1000f));
            Time.captureFramerate = 60;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.SetMuted(false);
            }
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator EachOniCarriesABreathThatIsSpatialAndShortRanged()
        {
            yield return Setup();
            foreach (OniController oni in onis)
            {
                OniBreath breath = oni.GetComponent<OniBreath>();
                Assert.NotNull(breath);
                Assert.AreEqual(1f, breath.Source.spatialBlend, "a 3D sound");
                Assert.AreEqual(10f, breath.Source.maxDistance, 0.5f, "about ten metres");
                Assert.IsTrue(breath.Source.loop);
            }
        }

        [UnityTest]
        public IEnumerator BreathingOnlyHappensWhileAnOniAmbushes()
        {
            yield return Setup();
            Assert.IsTrue(onis.All(o => !o.GetComponent<OniBreath>().IsBreathing), "quiet while searching");

            // 24 s of finding nothing, without waiting 24 s.
            Object.FindObjectOfType<GrayboxGame>().Director.Intel.Advance(30f);
            yield return Frames(10);

            OniController ambusher = onis.FirstOrDefault(o => o.State == OniState.Ambush);
            Assert.NotNull(ambusher, "an oni starts ambushing");
            Assert.IsTrue(ambusher.GetComponent<OniBreath>().IsBreathing);
            Assert.AreEqual(1, onis.Count(o => o.GetComponent<OniBreath>().IsBreathing), "only the ambusher breathes");

            // A sighting breaks the ambush; the breathing stops with it.
            PlayerController player = Object.FindObjectOfType<PlayerController>();
            player.Teleport(ambusher.transform.position + ambusher.transform.forward * 3f - Vector3.up * 0.9f);
            Physics.SyncTransforms();
            yield return Frames(45);
            Assert.AreNotEqual(OniState.Ambush, ambusher.State);
            Assert.IsFalse(ambusher.GetComponent<OniBreath>().IsBreathing);
        }

        [UnityTest]
        public IEnumerator BreathIsSilentWhenMuted()
        {
            yield return Setup();
            Object.FindObjectOfType<GrayboxGame>().Director.Intel.Advance(30f);
            yield return Frames(10);
            OniController ambusher = onis.First(o => o.State == OniState.Ambush);
            OniBreath breath = ambusher.GetComponent<OniBreath>();

            GrayboxAudio.Instance.SetMuted(true);
            yield return Frames(3);
            Assert.IsTrue(breath.Source.mute);

            GrayboxAudio.Instance.SetMuted(false);
            yield return Frames(3);
            Assert.IsFalse(breath.Source.mute);
        }

        [UnityTest]
        public IEnumerator TheBreathClipIsGeneratedLoopsCleanlyAndIsNotSilent()
        {
            yield return Setup();
            AudioClip clip = GrayboxAudio.Instance.BreathClip;
            Assert.NotNull(clip);
            Assert.That(clip.length, Is.InRange(2f, 4f));

            float[] samples = new float[clip.samples];
            clip.GetData(samples, 0);
            Assert.Greater(samples.Count(v => Mathf.Abs(v) > 0.05f), samples.Length / 10, "audible for a good part of the clip");
            Assert.Less(Mathf.Abs(samples[0]), 0.02f, "starts near silence so the loop has no click");
            Assert.Less(Mathf.Abs(samples[samples.Length - 1]), 0.02f, "ends near silence");
        }
    }
}
