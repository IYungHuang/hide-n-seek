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
