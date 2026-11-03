using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class OniStaminaPlayTests
    {
        private OniController oni;
        private PlayerController player;
        private RoomMap map;

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        private IEnumerator Setup()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            oni = onis[0];
            // The other onis leave the maze: a body standing in room (1, 1) blocks the sight line the test measures along
            // (the heavy oni's chest armour reaches 0.54 m ahead of its axis, past its 0.45 m capsule).
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].gameObject.SetActive(false);
            }

            player = Object.FindObjectOfType<PlayerController>();
            Object.FindObjectOfType<PlayerHealth>().MaxHealth = 999;
            Object.FindObjectOfType<PlayerHealth>().ResetHealth();
            player.InputSource = new ScriptedPlayerInput();
            map = GrayboxGame.Instance.Map;
            Time.captureFramerate = 60;
        }

        /// <summary>The player stands still in view; returns how far the oni got in half a second of chasing.</summary>
        private IEnumerator HalfSecondOfChase(bool tired, System.Action<float> result)
        {
            Vector3 c = map.Get(new RoomId(1, 1)).Center;
            player.Teleport(c + Vector3.right * 5f + Vector3.up * 0.1f);
            player.transform.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
            oni.enabled = false;
            yield return new WaitForSeconds(0f);
            for (int i = 0; i < 90; i++)
            {
                yield return null; // let the landing noise from the teleport fade
            }

            oni.ResetOni();
            oni.transform.position = c - Vector3.right * 5f + Vector3.up;
            oni.transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            Physics.SyncTransforms();
            oni.Endurance.Reset();
            if (tired)
            {
                oni.Endurance.Tick(9f, Exertion.Chase);
            }

            oni.enabled = true;
            for (int i = 0; i < 90; i++)
            {
                yield return null; // notice and get up to speed (a 150 kg oni needs about 1.3 s)
            }

            Vector3 start = oni.transform.position;
            for (int i = 0; i < 30; i++)
            {
                yield return null;
            }

            Assert.AreEqual(OniState.Chase, oni.State);
            result(Vector3.Distance(start, oni.transform.position));
        }

        [UnityTest]
        public IEnumerator ARestedOniChasesAtFullSpeed()
        {
            yield return Setup();
            float moved = 0f;
            yield return HalfSecondOfChase(false, d => moved = d);
            Assert.Greater(moved, oni.ChaseSpeed * 0.5f * 0.8f);
        }

        [UnityTest]
        public IEnumerator ATiredOniOnlyShufflesAtPatrolSpeed()
        {
            yield return Setup();
            float moved = 0f;
            yield return HalfSecondOfChase(true, d => moved = d);
            Assert.Less(moved, oni.PatrolSpeed * 0.5f * 1.15f, "no faster than a patrol walk");
            Assert.IsTrue(oni.Endurance.IsSpent);
        }

        [UnityTest]
        public IEnumerator ATirelessOniNeverSlowsNorPants()
        {
            // A kind with no stamina at all (a machine; the user's call, 2026-11-03): a chase as long as any never slows it.
            yield return Setup();
            oni.Endurance = new Tireless();
            oni.Endurance.Tick(60f, Exertion.Chase);
            float moved = 0f;
            yield return HalfSecondOfChase(true, d => moved = d);
            Assert.Greater(moved, oni.ChaseSpeed * 0.5f * 0.8f, "still at chase speed");
            Assert.IsFalse(oni.Endurance.IsSpent);
            Assert.IsFalse(oni.GetComponent<OniBreath>().IsBreathing, "and no heavy breathing");
        }

        [UnityTest]
        public IEnumerator ATiredOniBreathesHeavilyAndItsConeFades()
        {
            yield return Setup();
            OniBreath breath = oni.GetComponent<OniBreath>();
            OniVisionFan fan = oni.GetComponent<OniVisionFan>();
            yield return null;
            yield return null;
            float restedAlpha = fan.Mesh.colors[0].a;
            Assert.IsFalse(breath.IsBreathing);

            oni.Endurance.Tick(9f, Exertion.Chase);
            yield return null;
            yield return null;
            Assert.IsTrue(breath.IsBreathing, "you can hear that it is spent");
            Assert.Less(fan.Mesh.colors[0].a, restedAlpha * 0.7f, "the cone looks weaker");
        }

        [UnityTest]
        public IEnumerator ResettingTheRoundRestsTheOni()
        {
            yield return Setup();
            oni.Endurance.Tick(9f, Exertion.Chase);
            GrayboxGame.Instance.ResetRound();
            Assert.IsFalse(oni.Endurance.IsSpent);
        }
    }
}
