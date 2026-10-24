using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class PostureTests
    {
        private PlayerController player;
        private ScriptedPlayerInput input;
        private OniController oni;
        private RoomMap map;

        private IEnumerator Setup()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            foreach (OniController each in onis)
            {
                each.enabled = false;
            }

            oni = onis[0];
            player = Object.FindObjectOfType<PlayerController>();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            map = Object.FindObjectOfType<GrayboxGame>().Map;
            Time.captureFramerate = 60;
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        private IEnumerator Crouch()
        {
            input.Current.Crouch = true;
            yield return Frames(30);
        }

        private static GameObject Box(Vector3 bottomCentre, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "TestBox";
            box.transform.position = bottomCentre + Vector3.up * (size.y * 0.5f);
            box.transform.localScale = size;
            Physics.SyncTransforms();
            return box;
        }

        [UnityTest]
        public IEnumerator CrouchToggleLowersAndRaisesBody()
        {
            yield return Setup();
            CharacterController body = player.GetComponent<CharacterController>();

            yield return Crouch();
            Assert.AreEqual(1.1f, body.height, 0.02f);
            Assert.AreEqual(1.65f * 1.1f / 1.8f, player.Cam.transform.localPosition.y, 0.02f);
            Assert.AreEqual(Posture.Crouch, player.Posture);

            yield return Crouch();
            Assert.AreEqual(1.8f, body.height, 0.02f);
            Assert.AreEqual(1.65f, player.Cam.transform.localPosition.y, 0.02f);
        }

        [UnityTest]
        public IEnumerator CrouchedPlayerMovesSlowly()
        {
            yield return Setup();
            yield return Crouch();

            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Frames(90);

            Assert.AreEqual(Gait.Crouch, player.CurrentGait);
            Assert.LessOrEqual(player.PlanarVelocity.magnitude, 1.45f);
            Assert.Greater(player.PlanarVelocity.magnitude, 1f, "still creeps forward");
        }

        [UnityTest]
        public IEnumerator CannotStandUnderLowRoof()
        {
            yield return Setup();
            yield return Crouch();

            Vector3 feet = player.transform.position;
            GameObject roof = Box(feet + Vector3.up * 1.2f, new Vector3(3f, 0.3f, 3f));
            input.Current.Crouch = true;
            yield return Frames(60);
            Assert.LessOrEqual(player.CurrentHeight, 1.21f);
            Assert.AreEqual(Posture.Stand, player.Posture, "wants to stand, the roof holds it down");

            Object.Destroy(roof);
            yield return null;
            Physics.SyncTransforms();
            yield return Frames(60);
            Assert.AreEqual(1.8f, player.CurrentHeight, 0.02f);
        }

        [UnityTest]
        public IEnumerator OniCannotSeeCrouchedPlayerBehindCrate()
        {
            yield return Setup();
            PlayerRig rig = player.GetComponent<PlayerRig>();
            Vector3 feet = player.transform.position;
            Vector3 away = player.transform.forward;

            oni.transform.position = feet + away * 4f + Vector3.up * (oni.Body.Height * 0.5f);
            oni.transform.rotation = Quaternion.LookRotation(-away, Vector3.up);
            Box(feet + away * 1f, new Vector3(1.2f, 1.2f, 1.2f)).transform.rotation = Quaternion.LookRotation(away, Vector3.up);
            Physics.SyncTransforms();
            yield return null;

            Assert.IsTrue(oni.EvaluateSight(rig), "standing, the head shows over the crate");

            yield return Crouch();
            Physics.SyncTransforms();
            Assert.IsFalse(oni.EvaluateSight(rig), "crouched, the crate hides the head");
        }
    }
}
