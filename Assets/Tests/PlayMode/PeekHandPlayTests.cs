using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Holding a door ajar is done with the hand (the user's pick, 2026-11-07): the body steps up to the door, the left hand lies on the leaf.</summary>
    public class PeekHandPlayTests
    {
        [DefaultExecutionOrder(20000)]
        private sealed class LateProbe : MonoBehaviour
        {
            public System.Action Act;

            private void LateUpdate() => Act?.Invoke();
        }

        private PlayerRig rig;
        private ScriptedPlayerInput input;
        private Door door;

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        private IEnumerator Scene(float distance, bool crouched)
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.gameObject.SetActive(false);
            }

            rig = GrayboxGame.Instance.Players[0];
            rig.Pressure.SetSafeSeconds(100000f);
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            foreach (Door each in GrayboxGame.Instance.Map.Doors)
            {
                if (each.Kind == DoorKind.StandardSwing && !each.FacesNothing)
                {
                    door = each;
                    break;
                }
            }

            rig.Controller.MoveTo(door.Midpoint - door.Normal * distance + Vector3.up * 0.1f);
            rig.transform.rotation = Quaternion.LookRotation(door.Normal, Vector3.up);
            Physics.SyncTransforms();
            if (crouched)
            {
                rig.Controller.PostureState.Set(Posture.Crouch);
            }

            Time.captureFramerate = 60;
            yield return Seconds(0.8f);
        }

        private static IEnumerator Seconds(float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                yield return null;
            }
        }

        private float PlaneDistance => Mathf.Abs(Vector3.Dot(rig.Controller.PhysicalPosition - door.Midpoint, door.Normal));

        /// <summary>The user's recording, 2026-11-07: E and W held together, the hand let go and took hold again every few frames off the door's middle.</summary>
        [UnityTest]
        public IEnumerator PressingForwardWhileHoldingStaysAtTheCrack([Values(0f, 0.3f, -0.3f)] float aside)
        {
            yield return Scene(1.2f, false);
            rig.Controller.MoveTo(door.Midpoint - door.Normal * 1.2f + door.Direction * aside + Vector3.up * 0.1f);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            input.Current = new PlayerInputFrame { Peek = true };
            yield return Seconds(2.5f);
            Assert.IsTrue(rig.Peek.IsPeeking, "setup: in hand");
            input.Current = new PlayerInputFrame { Peek = true, MoveY = 1f };
            int lost = 0;
            float worstAngle = 0f;
            float worstStep = 0f;
            float lastAngle = Mathf.Abs(door.Angle);
            float worstPlane = 0f;
            float heldAngle = Mathf.Abs(door.Angle);
            float start = Time.time;
            while (Time.time - start < 3f)
            {
                yield return null;
                lost += rig.Peek.IsPeeking ? 0 : 1;
                worstAngle = Mathf.Max(worstAngle, Mathf.Abs(Mathf.Abs(door.Angle) - heldAngle));
                worstStep = Mathf.Max(worstStep, Mathf.Abs(Mathf.Abs(door.Angle) - lastAngle));
                lastAngle = Mathf.Abs(door.Angle);
                worstPlane = Mathf.Max(worstPlane, Mathf.Abs(PlaneDistance - PlayerPeek.StandAt));
            }

            Debug.Log($"PEEKWALK aside {aside}: lost {lost} frames, angle off by {worstAngle:F1}, most in a frame {worstStep:F2}, plane off by {worstPlane:F3}");
            Assert.AreEqual(0, lost, "the hand stays on");
            Assert.Less(worstAngle, 4f, "the crack stays about as it is");
            Assert.Less(worstStep, 0.5f, "and does not jump");
            Assert.Less(worstPlane, 0.08f, "the body stays where it stands");
        }

        [UnityTest]
        public IEnumerator WalkingUpWithForwardHeldStopsAtTheCrack()
        {
            yield return Scene(1.2f, false);
            input.Current = new PlayerInputFrame { Peek = true, MoveY = 1f };
            yield return Seconds(3f);
            Assert.IsTrue(rig.Peek.IsPeeking);
            Assert.Less(Vector3.Dot(rig.Controller.PhysicalPosition - door.Midpoint, door.Normal), 0f, "it has not gone through");
        }

        /// <summary>The hand stays where it lies on the leaf while the body turns under it (the user's recording, 2026-11-07), and comes off past the turn a body can hold.</summary>
        [UnityTest]
        public IEnumerator TheHandStaysOnTheLeafWhileTheBodyTurns([Values(-70f, 70f)] float turn)
        {
            yield return Scene(0.6f, false);
            input.Current = new PlayerInputFrame { Peek = true };
            yield return Seconds(2.5f);
            PlayerBodyView body = rig.GetComponentInChildren<PlayerBodyView>();
            Transform wrist = body.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.LeftHand);
            Vector3 at = Vector3.zero;
            LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
            probe.Act = () => at = wrist.position;
            yield return null;
            yield return null;
            Vector3 before = at;
            Quaternion square = rig.transform.rotation;
            Vector3 stood = rig.Controller.PhysicalPosition;
            float worst = 0f;
            for (float yaw = 0f; Mathf.Abs(yaw) < Mathf.Abs(turn); yaw += turn / 60f)
            {
                rig.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * square;
                yield return null;
                worst = Mathf.Max(worst, Vector3.Distance(at, before));
            }

            yield return Seconds(0.5f);
            worst = Mathf.Max(worst, Vector3.Distance(at, before));
            Debug.Log($"PEEKTURN {turn}: wrist moved {worst:F3} m, peeking {rig.Peek.IsPeeking}, yaw off {Vector3.Angle(rig.transform.forward, door.Normal):F0}");
            Debug.Log($"PEEKTURN {turn}: body moved {Vector3.Distance(rig.Controller.PhysicalPosition, stood):F3} m");
            Assert.IsTrue(rig.Peek.IsPeeking, "still in hand");
            Assert.Less(Vector3.Distance(rig.Controller.PhysicalPosition, stood), 0.05f, "the body stays where it stands");
            Assert.Less(worst, 0.03f, "the wrist stays where it was laid");

            rig.transform.rotation = Quaternion.Euler(0f, Mathf.Sign(turn) * 120f, 0f) * square;
            yield return Seconds(0.3f);
            Debug.Log($"PEEKTURN {turn} far: yaw off {Vector3.Angle(rig.transform.forward, door.Normal):F0} peeking {rig.Peek.IsPeeking}");
            Assert.IsFalse(rig.Peek.IsPeeking, "turned too far, it lets go");
            Object.Destroy(probe.gameObject);
        }

        [UnityTest]
        public IEnumerator FarFromTheDoorTheBodyFirstStepsUpAndOnlyThenItOpens()
        {
            yield return Scene(1.2f, false);
            input.Current = new PlayerInputFrame { Peek = true };
            yield return null;
            yield return null;
            Assert.IsTrue(rig.Peek.IsSteppingIn, "it walks up to the door");
            Assert.IsFalse(rig.Peek.IsPeeking, "the hand is not on it yet");
            Assert.Less(Mathf.Abs(door.Angle), 1f);
            yield return Seconds(2.5f);
            Assert.IsTrue(rig.Peek.IsPeeking);
            Assert.Less(PlaneDistance, PlayerPeek.StandAt + 0.1f);
            Assert.AreEqual(door.HeldPeekAngle, Mathf.Abs(door.Angle), 1.5f);
            input.Current = default;
            yield return Seconds(0.2f);
            Assert.IsFalse(rig.Peek.IsPeeking);
        }

        [UnityTest]
        public IEnumerator TheFingersLieOnTheLeaf([Values(false, true)] bool crouched)
        {
            yield return Scene(0.6f, crouched);
            input.Current = new PlayerInputFrame { Peek = true };
            yield return Seconds(2.5f);
            PlayerBodyView body = rig.GetComponentInChildren<PlayerBodyView>();
            Assert.AreEqual(1f, body.PeekWeight, 1e-3f);
            Animator animator = body.GetComponent<Animator>();
            HumanBodyBones[] tips = { HumanBodyBones.LeftIndexDistal, HumanBodyBones.LeftMiddleDistal, HumanBodyBones.LeftRingDistal, HumanBodyBones.LeftLittleDistal, HumanBodyBones.LeftHand };
            float[] gaps = new float[tips.Length];
            LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
            probe.Act = () =>
            {
                for (int i = 0; i < tips.Length; i++)
                {
                    Vector3 at = animator.GetBoneTransform(tips[i]).position;
                    float best = float.MaxValue;
                    foreach (Collider c in door.GetComponentsInChildren<Collider>())
                    {
                        if (c.name.StartsWith("Leaf"))
                        {
                            best = Mathf.Min(best, Vector3.Distance(c.ClosestPoint(at), at));
                        }
                    }

                    gaps[i] = best;
                }
            };
            yield return null;
            yield return null;
            Object.Destroy(probe.gameObject);
            Debug.Log($"PEEKHAND crouched {crouched}: plane {PlaneDistance:F2} angle {door.Angle:F1} gaps {string.Join(" ", System.Array.ConvertAll(gaps, g => g.ToString("F3")))}");
            for (int i = 0; i < tips.Length; i++)
            {
                Assert.Less(gaps[i], 0.04f, tips[i] + " is on the leaf");
            }
        }
    }
}
