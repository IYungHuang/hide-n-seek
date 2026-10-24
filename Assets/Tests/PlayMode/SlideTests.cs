using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class SlideTests
    {
        private PlayerController player;
        private ScriptedPlayerInput input;
        private Vector3 start;
        private Vector3 across;

        private IEnumerator Setup()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                each.enabled = false;
            }

            player = Object.FindObjectOfType<PlayerController>();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            Time.captureFramerate = 60;

            // Start near one side of the room and face across it, so a sprint and a slide have room.
            RoomMap map = Object.FindObjectOfType<GrayboxGame>().Map;
            Room room = map.Nearest(player.transform.position);
            across = Vector3.forward;
            start = new Vector3(room.Center.x, player.transform.position.y, room.Center.z) - across * 5.5f;
            player.Teleport(start + Vector3.up * 0.05f);
            player.transform.rotation = Quaternion.LookRotation(across, Vector3.up);
            Physics.SyncTransforms();
            yield return Frames(40);

            // The spawn point is above the floor: measure from where the feet landed.
            start.y = player.transform.position.y;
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

        private float Along => Vector3.Dot(player.transform.position - start, across);

        /// <summary>Sprints until <paramref name="distance"/> metres along, then presses crouch.</summary>
        private IEnumerator SprintThenCrouchAt(float distance)
        {
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            for (int i = 0; i < 180 && Along < distance; i++)
            {
                yield return null;
            }

            Assert.GreaterOrEqual(player.PlanarVelocity.magnitude, 5f, "sprinting fast enough to slide");
            input.Current.Crouch = true;
        }

        [UnityTest]
        public IEnumerator SlideNeedsSprintSpeed()
        {
            yield return Setup();
            input.Current.MoveY = 1f;
            input.Current.Walk = true;
            yield return Frames(60);

            input.Current.Crouch = true;
            yield return Frames(5);
            Assert.IsFalse(player.IsSliding);
            Assert.AreEqual(Posture.Crouch, player.Posture);
        }

        [UnityTest]
        public IEnumerator SlideCarriesSpeedThenEndsCrouched()
        {
            yield return Setup();
            yield return SprintThenCrouchAt(3f);
            yield return Frames(10);
            Assert.IsTrue(player.IsSliding);
            Assert.LessOrEqual(player.CurrentHeight, 0.65f);

            int frames = 0;
            while (player.IsSliding && frames < 80)
            {
                frames++;
                yield return null;
            }

            Assert.IsFalse(player.IsSliding, "the slide ends within 1.3 s");
            Assert.AreEqual(Posture.Crouch, player.Posture);
            yield return Frames(30);
            Assert.AreEqual(1.1f, player.CurrentHeight, 0.02f);
        }

        [UnityTest]
        public IEnumerator SlideCostsStaminaAndMakesNoise()
        {
            yield return Setup();
            Stamina pool = player.GetComponent<PlayerStamina>().EnsurePool();
            yield return SprintThenCrouchAt(3f);
            float before = pool.Current;
            yield return null;

            Assert.IsTrue(player.IsSliding);
            Assert.AreEqual(before - 20f, pool.Current, 1f);
            Assert.AreEqual(1f, player.NoiseLevel);
        }

        [UnityTest]
        public IEnumerator SlideEndingUnderRoofStaysCrouched()
        {
            yield return Setup();
            GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.name = "TestRoof";
            roof.transform.localScale = new Vector3(3f, 0.3f, 8f);
            roof.transform.position = start + across * (5.5f + 4f) + Vector3.up * (1.2f + 0.15f);
            Physics.SyncTransforms();

            yield return SprintThenCrouchAt(4f);
            int frames = 0;
            yield return null;
            while (player.IsSliding && frames < 90)
            {
                frames++;
                yield return null;
            }

            Assert.Greater(Along, 5.5f + player.Body.Radius, "the slide carried the body under the roof");
            input.Current = default;
            input.Current.Crouch = true;
            yield return Frames(60);

            Assert.AreEqual(Posture.Stand, player.Posture);
            Assert.LessOrEqual(player.CurrentHeight, 1.21f, "the roof holds it down");
        }

        [UnityTest]
        public IEnumerator CrouchWalkingIsQuietToTheOni()
        {
            yield return Setup();
            input.Current.Crouch = true;
            yield return Frames(30);
            input.Current.MoveY = 1f;
            yield return Frames(30);

            Assert.AreEqual(Gait.Crouch, player.CurrentGait);
            Assert.IsFalse(OniController.MovesAudibly(player), "creeping crouched is as quiet as walking");
            Assert.IsFalse(OniController.IsLoudMoment(player));
        }

        [UnityTest]
        public IEnumerator SlideIsLoudLikeALanding()
        {
            yield return Setup();
            yield return SprintThenCrouchAt(3f);
            yield return null;

            Assert.IsTrue(player.IsSliding);
            Assert.IsTrue(OniController.MovesAudibly(player));
            Assert.IsTrue(OniController.IsLoudMoment(player), "the oni hears a slide as far as a landing");
        }

        [UnityTest]
        public IEnumerator CannotSlideInTheAir()
        {
            yield return Setup();
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            for (int i = 0; i < 180 && Along < 3f; i++)
            {
                yield return null;
            }

            input.Current.Jump = true;
            yield return Frames(6);
            Assert.IsFalse(player.GetComponent<CharacterController>().isGrounded, "airborne");
            input.Current.Crouch = true;
            yield return null;
            Assert.IsFalse(player.IsSliding);
        }

        [UnityTest]
        public IEnumerator EndingASlideIsNotALanding()
        {
            yield return Setup();
            yield return SprintThenCrouchAt(3f);
            yield return Frames(3);
            int frames = 0;
            while (player.IsSliding && frames < 90)
            {
                frames++;
                Assert.IsFalse(player.IsLandingNoisy, "frame " + frames + " of the slide: no landing");
                yield return null;
            }

            for (int i = 0; i < 30; i++)
            {
                Assert.IsFalse(player.IsLandingNoisy, "frame " + i + " after the slide: no landing");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ResetMidSlideStandsUp()
        {
            yield return Setup();
            yield return SprintThenCrouchAt(3f);
            yield return Frames(5);
            Assert.IsTrue(player.IsSliding);

            input.Current = default;
            player.Teleport(start + Vector3.up * 0.05f);
            yield return null;

            Assert.IsFalse(player.IsSliding);
            Assert.AreEqual(1.8f, player.CurrentHeight, 0.01f);
            Assert.Less(player.PlanarVelocity.magnitude, 0.01f);
        }
    }
}
