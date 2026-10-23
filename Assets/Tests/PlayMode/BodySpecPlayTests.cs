using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class BodySpecPlayTests
    {
        private GrayboxGame game;
        private OniController oni;
        private PlayerController player;
        private Vector3 c;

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
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].enabled = false;
            }

            game = GrayboxGame.Instance;
            player = game.Player;
            game.Health.MaxHealth = 999;
            game.Health.ResetHealth();
            player.InputSource = new ScriptedPlayerInput();
            c = game.Map.Get(new RoomId(1, 1)).Center;
            Time.captureFramerate = 60;
        }

        private void Place(Vector3 oniAt, Vector3 playerAt)
        {
            oni.enabled = false;
            player.Teleport(playerAt + Vector3.up * 0.1f);
            player.transform.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
            oni.ResetOni();
            oni.transform.position = oniAt + Vector3.up;
            oni.transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            Physics.SyncTransforms();
        }

        private static GameObject Block(Vector3 centre, Vector3 size)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.transform.position = centre;
            block.transform.localScale = size;
            Physics.SyncTransforms();
            return block;
        }

        [UnityTest]
        public IEnumerator TheBodiesStartAsTodaysNumbers()
        {
            yield return Setup();
            CharacterController body = player.GetComponent<CharacterController>();
            Assert.AreEqual(1.8f, body.height, 0.001f);
            Assert.AreEqual(0.35f, body.radius, 0.001f);
            Assert.AreEqual(0.9f, body.center.y, 0.001f);
            Assert.AreEqual(1.65f, player.Cam.transform.localPosition.y, 0.001f);
            Assert.AreEqual(0.35f, ((IDoorBody)player).Radius);
            Assert.AreEqual(0.45f, ((IDoorBody)oni).Radius);
        }

        [UnityTest]
        public IEnumerator ADifferentOniBodyChangesWhatTheRulesUse()
        {
            yield return Setup();
            Place(c - Vector3.right * 1.25f, c + Vector3.right * 1.25f);
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;

            // 2.5 m apart in the open: out of the default 1.4 m reach, inside a 3 m reach.
            oni.enabled = true;
            int before = game.Health.CurrentHealth;
            for (int i = 0; i < 90; i++)
            {
                yield return null;
            }

            Assert.AreEqual(before, game.Health.CurrentHealth, "default reach is 1.4 m");

            oni.Body.CatchReach = 3f;
            oni.Body.Radius = 0.9f;
            for (int i = 0; i < 90; i++)
            {
                yield return null;
            }

            Assert.Less(game.Health.CurrentHealth, before, "a longer reach catches");
            Assert.AreEqual(0.9f, ((IDoorBody)oni).Radius, "the door sees the new size");
        }

        [UnityTest]
        public IEnumerator TheOnisEyeHeightDecidesWhatItCanSeeOver()
        {
            yield return Setup();
            Place(c - Vector3.right * 2.5f, c + Vector3.right * 2.5f);

            // A lintel between them, higher than the default eyes' line of sight and lower than a tall creature's.
            GameObject lintel = Block(new Vector3(c.x - 1.5f, 2.45f, c.z), new Vector3(0.3f, 1.1f, 3f));
            Object.Destroy(lintel.GetComponent<Renderer>());
            Assert.IsTrue(oni.EvaluateSight(), "default eyes look under it");

            oni.Body.EyeHeight = 1.6f;
            Assert.IsFalse(oni.EvaluateSight(), "a taller creature's line of sight clips it");
            oni.Body.EyeHeight = 0.8f;
            Object.Destroy(lintel);
        }

        [UnityTest]
        public IEnumerator ThePlayersBodyDecidesWhereTheOniAimsAndWhereTheCameraSits()
        {
            yield return Setup();
            Place(c - Vector3.right * 2.5f, c + Vector3.right * 2.5f);

            GameObject wall = Block(new Vector3(c.x + 1.5f, 0.6f, c.z), new Vector3(0.3f, 1.2f, 3f));
            Assert.IsTrue(oni.EvaluateSight(), "the head is above the low wall");

            player.Body.SightTargetHeight = 0.9f;
            Assert.IsFalse(oni.EvaluateSight(), "a body that is only visible low down hides behind it");
            Object.Destroy(wall);

            player.Body.CameraHeight = 1.2f;
            player.ApplyBody();
            Assert.AreEqual(1.2f, player.Cam.transform.localPosition.y, 0.001f);
            player.Body.Height = 1.2f;
            player.Body.Radius = 0.5f;
            player.ApplyBody();
            CharacterController body = player.GetComponent<CharacterController>();
            Assert.AreEqual(1.2f, body.height, 0.001f);
            Assert.AreEqual(0.5f, body.radius, 0.001f);
            Assert.AreEqual(0.6f, body.center.y, 0.001f);
        }
    }
}
