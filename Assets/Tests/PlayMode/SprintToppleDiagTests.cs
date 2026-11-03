using System.Collections;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Diagnostic (the user, 2026-11-04: a sprint from 6.5 m into the array's long side left it standing, one from 3 m knocked it
    /// down): a rested player sprints from several run-ups into the gas cylinder array turned as in the recording (yaw 0, the body
    /// meets the 0.88 m face and the array is 1.1 m deep along the hit). Logs, per physics step around the hit, the player's speed,
    /// whether the arms box is out, which of the player's colliders touch the array, how high and how hard, and the array's tilt.
    /// </summary>
    public class SprintToppleDiagTests : PropArenaTests
    {
        private sealed class ContactRecorder : MonoBehaviour
        {
            public readonly StringBuilder Step = new StringBuilder();

            private void OnCollisionEnter(Collision c) => Note(c, "enter");

            private void OnCollisionStay(Collision c) => Note(c, "stay");

            private void Note(Collision c, string kind)
            {
                if (c.collider.GetComponentInParent<PlayerController>() == null)
                {
                    return;
                }

                float low = 9f, high = -9f;
                for (int i = 0; i < c.contactCount; i++)
                {
                    float y = c.GetContact(i).point.y;
                    low = Mathf.Min(low, y);
                    high = Mathf.Max(high, y);
                }

                Step.Append($" [{kind} {c.collider.name} y {low:F2}-{high:F2} J {c.impulse.magnitude:F0}]");
            }
        }

        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator DiagSprintRunUps()
        {
            yield return PropArena();
            rig.Pressure.SafeSeconds = 1000000f;
            var log = new StringBuilder("SPRINTTOPPLE");
            foreach (float runUp in new[] { 2f, 3f, 4f, 5f, 6.5f })
            {
                foreach (float yaw in new[] { 0f, 90f })
                {
                    yield return One(runUp, yaw, log);
                }
            }

            Debug.Log(log.ToString());
        }

        private IEnumerator One(float runUp, float yaw, StringBuilder log)
        {
            input.Current = default;
            rig.Stamina.ResetStamina();
            Vector3 at = InSpawnRoom(1.5f, 0f);
            PhysicalProp prop = SpawnProp(PropKind.GasCylinder, at, yaw);
            ContactRecorder recorder = prop.Body.gameObject.AddComponent<ContactRecorder>();
            float half = yaw == 0f ? PropShapes.GasCylinderHalfX : PropShapes.GasCylinderHalfZ;
            Vector3 start = at - Vector3.right * (half + rig.Controller.Body.Radius + runUp);
            Teleport(rig.Controller, new Vector3(start.x, 0.05f, start.z));
            rig.transform.rotation = Quaternion.LookRotation(Vector3.right);
            Physics.SyncTransforms();
            yield return Seconds(0.8f);
            input.Current.Sprint = true;
            input.Current.MoveY = 1f;
            PushHands hands = rig.Controller.GetComponentInChildren<PushHands>();
            log.Append($"\n run-up {runUp} m, yaw {yaw}:");
            float t0 = Time.time, tilt = 0f;
            bool touched = false;
            int after = 0;
            while (Time.time - t0 < 4f)
            {
                recorder.Step.Clear();
                yield return new WaitForFixedUpdate();
                tilt = Mathf.Max(tilt, Vector3.Angle(prop.transform.up, Vector3.up));
                float gap = prop.ClosestPoint(rig.Controller.PhysicalPosition).x - rig.Controller.PhysicalPosition.x;
                if (recorder.Step.Length > 0)
                {
                    touched = true;
                }

                if (gap < 1.2f && after < 30)
                {
                    log.Append($"\n  t {Time.time - t0:F2} v {rig.Controller.PlanarVelocity.magnitude:F2} gap {gap:F2} arms {(hands != null && hands.IsOut)}"
                        + $" sta {rig.Stamina.Pool.Current:F0} tilt {Vector3.Angle(prop.transform.up, Vector3.up):F1} propv {prop.Body.linearVelocity.magnitude:F2} w {prop.Body.angularVelocity.magnitude:F2}{recorder.Step}");
                    if (touched)
                    {
                        after++;
                    }
                }
            }

            input.Current = default;
            log.Append($"\n  => tilt max {tilt:F0}, toppled {prop.IsToppled}");
            Object.Destroy(prop.gameObject);
            yield return Seconds(0.5f);
        }
    }
}
