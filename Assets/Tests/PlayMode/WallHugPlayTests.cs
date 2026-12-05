using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Back-to-the-wall mode (the user's picks, 2026-12-05): the key toggles it, the body shuffles along the wall, the view looks within range.</summary>
    public class WallHugPlayTests
    {
        private PlayerController player;
        private ScriptedPlayerInput input;
        private Vector3 wallNormal;
        private Vector3 wallPoint;

        private IEnumerator Setup()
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

            player = Object.FindObjectOfType<PlayerController>();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            Time.captureFramerate = 60;
            yield return null;

            // The nearest flat upright wall face around the spawn, then stand a hand's width from it, facing along it.
            Vector3 origin = player.transform.position + Vector3.up * 0.95f;
            float best = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                if (Physics.Raycast(origin, direction, out RaycastHit hit, 30f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore)
                    && hit.rigidbody == null && Mathf.Abs(hit.normal.y) < 0.1f && hit.distance < best)
                {
                    best = hit.distance;
                    wallNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                    wallPoint = hit.point;
                }
            }

            Assert.Less(best, 30f, "a wall was found");
            // Only walls straight on to an axis (the generated rooms are hexagonal: faces are 60 degrees apart).
            Vector3 spot = wallPoint + wallNormal * (player.Body.Radius + 0.15f);
            spot.y = player.transform.position.y;
            player.Rigid.position = spot;
            player.transform.position = spot;
            player.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, wallNormal));
            Physics.SyncTransforms();
            for (int i = 0; i < 20; i++)
            {
                yield return null;
            }
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        private float DistanceToWall()
        {
            return Vector3.Dot(player.transform.position - wallPoint, wallNormal);
        }

        [UnityTest]
        public IEnumerator TheKeyStartsAndEndsTheModeNextToAWall()
        {
            yield return Setup();
            Assert.IsFalse(player.WallHug.Active);
            input.Current.WallHug = true;
            yield return null;
            Assert.IsTrue(player.WallHug.Active, "the key next to a wall starts it");
            Assert.AreEqual(1f, Vector3.Dot(player.WallHug.Normal, wallNormal), 0.01f, "the wall is the one found");

            input.Current.WallHug = true;
            yield return null;
            Assert.IsFalse(player.WallHug.Active, "the key again ends it");
        }

        [UnityTest]
        public IEnumerator TheBodyTurnsItsBackToTheWallAndShufflesAlongIt()
        {
            yield return Setup();
            input.Current.WallHug = true;
            yield return null;
            for (int i = 0; i < 40; i++)
            {
                yield return null;
            }

            Assert.AreEqual(1f, Vector3.Dot(player.transform.forward, wallNormal), 0.02f, "the body faces straight out of the wall");
            Vector3 start = player.transform.position;
            float gap = DistanceToWall();
            input.Current.MoveX = 1f;
            for (int i = 0; i < 90; i++)
            {
                yield return null;
            }

            Vector3 moved = player.transform.position - start;
            float along = Vector3.Dot(moved, player.WallHug.Tangent);
            float into = Vector3.Dot(moved, wallNormal);
            Debug.Log($"[WallHugPlay] moved along {along:F3} m in 1.5 s, off the wall by {into:F3} m, gap {gap:F3} -> {DistanceToWall():F3}");
            Assert.AreEqual(WallHugRules.Speed * 1.5f, along, 0.25f, "the body moves along the wall at the fixed speed");
            Assert.Less(Mathf.Abs(DistanceToWall() - gap), 0.06f, "the body stays at the wall");
            Assert.IsTrue(player.WallHug.Moving);

            input.Current.MoveX = -1f;
            Vector3 back = player.transform.position;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
            }

            Assert.Less(Vector3.Dot(player.transform.position - back, player.WallHug.Tangent), -0.2f, "the other way goes the other way");
        }

        [UnityTest]
        public IEnumerator ForwardJumpCrouchAndSprintDoNothingWhileHugging()
        {
            yield return Setup();
            input.Current.WallHug = true;
            yield return null;
            for (int i = 0; i < 30; i++)
            {
                yield return null;
            }

            Vector3 start = player.transform.position;
            float height = player.CurrentHeight;
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            input.Current.Jump = true;
            yield return null;
            input.Current.Crouch = true;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
            }

            Vector3 moved = player.transform.position - start;
            Assert.Less(new Vector3(moved.x, 0f, moved.z).magnitude, 0.1f, "forward and sprint go nowhere");
            Assert.Less(Mathf.Abs(moved.y), 0.05f, "no jump");
            Assert.AreEqual(height, player.CurrentHeight, 0.01f, "no crouch");
            Assert.IsTrue(player.WallHug.Active);
        }

        [UnityTest]
        public IEnumerator TheViewTurnsWithinRangeWhileTheBodyStaysSquare()
        {
            yield return Setup();
            input.Current.WallHug = true;
            yield return null;
            for (int i = 0; i < 40; i++)
            {
                yield return null;
            }

            float bodyYaw = player.transform.eulerAngles.y;
            input.Current.LookX = 5f;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
            }

            input.Current.LookX = 0f;
            Assert.AreEqual(WallHugRules.MaxLookYaw, player.WallHug.LookOffset, 0.01f, "the view stops at the range");
            Assert.AreEqual(0f, Mathf.DeltaAngle(bodyYaw, player.transform.eulerAngles.y), 0.5f, "the body did not turn with the mouse");
            float viewYaw = player.Cam.transform.eulerAngles.y;
            Assert.AreEqual(WallHugRules.MaxLookYaw, Mathf.DeltaAngle(bodyYaw, viewYaw), 1f, "the camera looks that far round");

            // Leaving keeps the view where it was: the body takes the turn.
            input.Current.WallHug = true;
            yield return null;
            yield return null;
            Assert.IsFalse(player.WallHug.Active);
            Assert.AreEqual(0f, Mathf.DeltaAngle(viewYaw, player.Cam.transform.eulerAngles.y), 1f, "the view does not jump when the mode ends");
        }

        [UnityTest]
        public IEnumerator TheClipPlaysWhileHuggingAndTheHeadFollowsTheView()
        {
            yield return Setup();
            PlayerRig rig = player.GetComponent<PlayerRig>();
            if (rig == null || rig.BodyView == null || rig.BodyView.Animator == null)
            {
                Assert.Inconclusive("the player has no body view in this scene");
            }

            Animator animator = rig.BodyView.Animator;
            input.Current.WallHug = true;
            yield return null;
            for (int i = 0; i < 40; i++)
            {
                yield return null;
            }

            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("WallHugIdle"), "standing at the wall holds the planted pose");
            input.Current.MoveX = 1f;
            for (int i = 0; i < 40; i++)
            {
                yield return null;
            }

            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("WallHug"), "shuffling plays the clip");
            Assert.IsFalse(animator.GetBool("HugMirror"), "going right is the clip as authored");
            input.Current.MoveX = -1f;
            for (int i = 0; i < 40; i++)
            {
                yield return null;
            }

            Assert.IsTrue(animator.GetBool("HugMirror"), "going left is its mirror");

            input.Current.MoveX = 0f;
            for (int i = 0; i < 40; i++)
            {
                yield return null;
            }

            input.Current.LookX = 3f;
            for (int i = 0; i < 40; i++)
            {
                yield return null;
            }

            input.Current.LookX = 0f;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
            }

            float rightAngle = Mathf.DeltaAngle(player.transform.eulerAngles.y, rig.BodyView.HeadLook.FaceYawNow());
            Assert.AreEqual(WallHugRules.MaxLookYaw, rightAngle, 15f, "the face turned right toward the view");

            input.Current.LookX = -5f;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
            }

            input.Current.LookX = 0f;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
            }

            float leftAngle = Mathf.DeltaAngle(player.transform.eulerAngles.y, rig.BodyView.HeadLook.FaceYawNow());
            Assert.AreEqual(-WallHugRules.MaxLookYaw, leftAngle, 15f, "the face turned left toward the view");
        }
    }
}
