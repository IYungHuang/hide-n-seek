using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;

namespace HideNSeek.Tests
{
    public class PeekTests
    {
        private PlayerController player;
        private ScriptedPlayerInput input;
        private OniController oni;
        private RoomMap map;
        private Door door;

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
                onis[i].gameObject.SetActive(false);
            }

            oni.enabled = false;
            player = Object.FindObjectOfType<PlayerController>();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            map = Object.FindObjectOfType<GrayboxGame>().Map;
            door = map.Doors[0];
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

        private IEnumerator StandBeforeDoor(float distance)
        {
            player.Teleport(door.Midpoint - door.Normal * distance + Vector3.up * 0.1f);
            player.transform.rotation = Quaternion.LookRotation(door.Normal, Vector3.up);
            Physics.SyncTransforms();
            yield return Frames(45);
        }

        [UnityTest]
        public IEnumerator HoldingPeekOpensACrackAndReleasingClosesIt()
        {
            yield return Setup();
            Assert.Less(door.HeldPeekAngle, door.Definition.NoiseThresholdAngle, "a peek stays quiet");
            yield return StandBeforeDoor(0.5f);

            input.Current = new PlayerInputFrame { Peek = true };
            yield return Frames(120);
            Assert.AreEqual(door.HeldPeekAngle, Mathf.Abs(door.Angle), 1f);

            // The closer is a critically damped spring hinge: down from the crack to under half a degree takes a derived time.
            input.Current = default;
            yield return new WaitForSeconds(door.ClosingSeconds(door.Definition.PeekAngle, 0.5f) + 0.3f);
            Assert.IsTrue(door.Model.IsClosed);
        }

        [UnityTest]
        public IEnumerator PeekingForbidsSprint()
        {
            yield return Setup();
            yield return StandBeforeDoor(1.5f);

            input.Current = new PlayerInputFrame { Peek = true, Sprint = true, MoveY = 1f };
            yield return Frames(5);
            Assert.AreEqual(Gait.Walk, player.CurrentGait);
            Assert.IsFalse(player.IsSprinting);
        }

        [UnityTest]
        public IEnumerator TheCrackLetsOnlyAnAlignedRayThrough()
        {
            yield return Setup();
            yield return StandBeforeDoor(0.5f);
            input.Current = new PlayerInputFrame { Peek = true };
            yield return Frames(120);

            // Start past the player, at the door, so the ray does not hit the player standing in front of it.
            Vector3 from = door.Midpoint - door.Normal * 0.05f + Vector3.up * 1.2f;
            Vector3 to = door.Midpoint + door.Normal * 2f + Vector3.up * 1.2f;
            Assert.IsFalse(Physics.Linecast(from, to, ~0, QueryTriggerInteraction.Ignore), "a ray through the centre slit passes");

            Vector3 shift = door.Direction * 0.5f;
            Assert.IsTrue(Physics.Linecast(from + shift, to + shift, ~0, QueryTriggerInteraction.Ignore), "a ray off to the side is blocked");
        }

        [UnityTest]
        public IEnumerator AnOniFacingTheCrackSeesThePeekingPlayer()
        {
            yield return Setup();
            yield return StandBeforeDoor(0.5f);
            input.Current = new PlayerInputFrame { Peek = true };
            yield return Frames(120);

            oni.ResetOni();
            oni.transform.position = door.Midpoint + door.Normal * 2.5f + Vector3.up;
            oni.transform.rotation = Quaternion.LookRotation(-door.Normal, Vector3.up);
            Physics.SyncTransforms();
            Assert.IsTrue(oni.EvaluateSight(), "face to face through the crack");

            oni.transform.rotation = Quaternion.LookRotation(door.Normal, Vector3.up);
            Assert.IsFalse(oni.EvaluateSight(), "back turned");

            input.Current = default;
            yield return new WaitForSeconds(door.ClosingSeconds(door.Definition.PeekAngle, 0.5f) + 0.3f);
            oni.transform.rotation = Quaternion.LookRotation(-door.Normal, Vector3.up);
            Assert.IsFalse(oni.EvaluateSight(), "released: the door is shut again");
        }

        [UnityTest]
        public IEnumerator SomeoneElsePushingDoesNotLeaveTheDoorStuckAjar()
        {
            yield return Setup();
            yield return StandBeforeDoor(0.5f);
            input.Current = new PlayerInputFrame { Peek = true };
            yield return Frames(120);

            // Somebody else shoulders the door open from the far side: a real body, the oni, pushing with its legs.
            oni.enabled = true;
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            // The oni's origin is its middle: at the door's own height (the floor) it would stand half under the floor.
            Vector3 standing = Vector3.up * (oni.CurrentHeight * 0.5f);
            oni.MoveTo(door.Midpoint + door.Normal * 2.5f + standing);
            oni.transform.rotation = Quaternion.LookRotation(-door.Normal, Vector3.up);
            Physics.SyncTransforms();
            oni.ScriptedPress = -door.Normal * 3f;
            yield return new WaitForSeconds(1.5f);
            // It swings the leaves back toward the player, who stands close and stops them.
            Assert.Greater(Mathf.Abs(door.Angle - door.HeldPeekAngle * Mathf.Sign(door.Model.TargetAngle)), 2f, "the push moved the leaves off the held crack");

            oni.ScriptedPress = Vector3.zero;
            oni.MoveTo(door.Midpoint + door.Normal * 6f + standing);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(door.HeldPeekAngle, Mathf.Abs(door.Angle), 1.5f, "back to the held crack");

            input.Current = default;
            yield return new WaitForSeconds(door.ClosingSeconds(door.Definition.PeekAngle, 0.5f) + 0.3f);
            Assert.IsTrue(door.Model.IsClosed, "and shut once the key is released");
        }

        [UnityTest]
        public IEnumerator PeekDoesNothingOutOfRangeOrFacingAway()
        {
            yield return Setup();
            yield return StandBeforeDoor(2.5f);
            input.Current = new PlayerInputFrame { Peek = true };
            yield return Frames(120);
            Assert.IsTrue(door.Model.IsClosed, "too far");

            player.Teleport(door.Midpoint - door.Normal * 1.2f + Vector3.up * 0.1f);
            player.transform.rotation = Quaternion.LookRotation(-door.Normal, Vector3.up);
            Physics.SyncTransforms();
            yield return Frames(60);
            Assert.IsTrue(door.Model.IsClosed, "facing away from the door");
        }
    }
}
