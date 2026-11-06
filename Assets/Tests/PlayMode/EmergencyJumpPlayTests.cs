using System.Collections;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// What a jump across the gap between two rooms that stand apart comes to (D-081: a door opened by the alarm, or broken, shows the
    /// abyss from floor three on, and the rooms spread 4.4 m apart). Measurements only: nothing here asserts a result and nothing here may be
    /// used to tune the jump. Two slabs at the same height, a gap between them, a player running at the edge and jumping at the last
    /// step; the far slab stands still or moves away at the speed the spread moves a room at. Output lines start <c>JUMPGAP</c> and <c>JUMPEDGE</c>.
    /// </summary>
    public class EmergencyJumpPlayTests : GrabArenaTests
    {
        private static readonly Vector3 At = new Vector3(2000f, 0f, 2000f);

        private const float SlabLength = 14f;
        private const float SlabWidth = 3f;

        private GameObject nearSlab;
        private GameObject farSlab;

        [TearDown]
        public void JumpTearDown()
        {
            Object.Destroy(nearSlab);
            Object.Destroy(farSlab);
        }

        private IEnumerator Arena()
        {
            yield return Load(1);
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                each.gameObject.SetActive(false);
            }

            game = GrayboxGame.Instance;
            game.Run.MarkGrabbed();
            rig = game.Players[0];
            rig.Pressure.SetSafeSeconds(100000f);
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            Time.captureFramerate = 60;
        }

        /// <summary>Slabs with the near edge at z = At.z and the far one <paramref name="gap"/> beyond it; the far one drifts away at <paramref name="drift"/> m/s.</summary>
        private void Slabs(float gap, float drift)
        {
            nearSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nearSlab.transform.position = At + new Vector3(0f, -0.5f, -SlabLength * 0.5f);
            nearSlab.transform.localScale = new Vector3(SlabWidth, 1f, SlabLength);
            farSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            farSlab.transform.position = At + new Vector3(0f, -0.5f, gap + SlabLength * 0.5f);
            farSlab.transform.localScale = new Vector3(SlabWidth, 1f, SlabLength);
            if (drift > 0f)
            {
                Rigidbody body = farSlab.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.linearVelocity = Vector3.zero;
                farSlab.AddComponent<Drifter>().Speed = drift;
            }

            Physics.SyncTransforms();
        }

        private sealed class Drifter : MonoBehaviour
        {
            public float Speed;

            private void FixedUpdate()
            {
                GetComponent<Rigidbody>().MovePosition(GetComponent<Rigidbody>().position + Vector3.forward * (Speed * Time.fixedDeltaTime));
            }
        }

        private static PlayerInputFrame Gait(string name)
        {
            return name == "walk" ? new PlayerInputFrame { MoveY = 1f, Walk = true }
                : name == "sprint" ? new PlayerInputFrame { MoveY = 1f, Sprint = true }
                : new PlayerInputFrame { MoveY = 1f };
        }

        /// <summary>Runs up to the edge, jumps when the feet reach it, keeps pressing; reports whether the body ends on the far slab.</summary>
        private IEnumerator Cross(string gait, float gap, float drift, System.Action<string, bool> done)
        {
            Slabs(gap, drift);
            rig.Controller.MoveTo(At + new Vector3(0f, 0.05f, -9f));
            rig.Controller.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.3f);
            input.Current = Gait(gait);
            float start = Time.time;
            while (rig.Controller.PhysicalPosition.z < At.z - 0.05f && Time.time - start < 8f)
            {
                yield return null;
            }

            input.Current.Jump = true;
            yield return null;
            input.Current = Gait(gait);
            bool climbed = false;
            start = Time.time;
            while (Time.time - start < 3f)
            {
                climbed |= rig.Controller.Climb != null && rig.Controller.Climb.IsClimbing;
                if (rig.Controller.PhysicalPosition.y < -2f)
                {
                    break;
                }

                yield return null;
            }

            input.Current = default;
            Vector3 end = rig.Controller.PhysicalPosition;
            bool landed = end.y > -1f && end.z > farSlab.transform.position.z - SlabLength * 0.5f;
            done(landed ? "landed" : (climbed ? "climbed" : "fell"), climbed);
            Object.Destroy(nearSlab);
            Object.Destroy(farSlab);
            yield return null;
        }

        [UnityTest, Explicit("measurement: prints JUMPGAP lines; run by name"), Timeout(900000)]
        public IEnumerator MeasureSprintJumpAcrossTheGap()
        {
            yield return Arena();
            StringBuilder lines = new StringBuilder();
            foreach (bool moving in new[] { false, true })
            {
                foreach (float gap in new[] { 2f, 3f, 4f, 4.4f })
                {
                    foreach (string gait in new[] { "walk", "run", "sprint" })
                    {
                        string result = null;
                        yield return Cross(gait, gap, moving ? 0.8f : 0f, (r, _) => result = r);
                        string line = $"JUMPGAP gap={gap:F1} speed={gait} moving={moving} result={result}";
                        lines.AppendLine(line);
                        Debug.Log(line);
                        rig.Stamina?.ResetStamina();
                    }
                }
            }
        }

        [UnityTest, Explicit("measurement: prints JUMPEDGE lines; run by name"), Timeout(900000)]
        public IEnumerator MeasureGrabbingTheFarEdge()
        {
            yield return Arena();
            // Gaps a sprinting jump just misses: does the pull-up (PlayerClimb) take hold of the far edge? The far slab is level with the near
            // one, so its edge is not a ledge above the jump (ClimbRules), and the answer is expected to be "fell"; measured, not asserted.
            foreach (float gap in new[] { 4.4f, 5f, 5.5f, 6f })
            {
                string result = null;
                yield return Cross("sprint", gap, 0f, (r, _) => result = r);
                string line = $"JUMPEDGE gap={gap:F1} result={result}";
                Debug.Log(line);
                rig.Stamina?.ResetStamina();
            }
        }
    }
}
