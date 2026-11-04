using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Pulling up onto a fixed block the jump does not clear (<see cref="ClimbRules"/>): in the air, pressing toward a face whose top is
    /// in reach, with room for a crouched body on top. The body follows the clip's rise and forward travel in the block's own
    /// frame (so a block on a moving room carries the climb), by velocity so the engine still stops it on what it meets.
    /// </summary>
    public sealed class PlayerClimb : MonoBehaviour
    {
        /// <summary>How far ahead of the capsule the top of a block is looked for.</summary>
        private const float ProbeAhead = 0.25f;

        /// <summary>The hands take an edge within this angle of the way the body presses.</summary>
        private const float MaxAngleDegrees = 60f;

        private PlayerController controller;
        private Transform ledge;
        private Vector3 startLocal;
        private Vector3 rise;
        private Vector3 forward;
        private float entry;
        private bool wasStanding;
        private bool wasGravity;

        public bool IsClimbing { get; private set; }

        /// <summary>Time in the clip now (seconds), for the look.</summary>
        public float ClipSeconds { get; private set; }

        /// <summary>The time in the clip the climb entered at, for the look.</summary>
        public float EntrySeconds => entry;

        private void Awake()
        {
            controller = GetComponent<PlayerController>();
        }

        /// <summary>From the legs' step, in the air: starts a climb if the way the body presses meets an edge it can take.</summary>
        public bool TryBegin(Vector3 pressing, float floorY)
        {
            Vector3 flat = new Vector3(pressing.x, 0f, pressing.z);
            if (IsClimbing || flat.sqrMagnitude < 0.01f)
            {
                return false;
            }

            Vector3 dir = flat.normalized;
            float radius = controller.Body.Radius;
            Vector3 feet = controller.Rigid.position;
            Vector3 probe = feet + dir * (radius + ProbeAhead);
            probe.y = floorY + ClimbRules.MaxLedge + 0.5f;
            if (!Physics.Raycast(probe, Vector3.down, out RaycastHit top, ClimbRules.MaxLedge + 0.5f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore)
                || top.normal.y < 0.7f
                || !IsFixed(top.collider))
            {
                return false;
            }

            float ledgeY = top.point.y;
            if (!ClimbRules.CanClimb(ledgeY - floorY, ledgeY - feet.y, controller.JumpHeight))
            {
                return false;
            }

            // The face under the edge: square enough to the way the body presses, and within reach of the capsule.
            Vector3 chest = new Vector3(feet.x, ledgeY - 0.05f, feet.z);
            if (!Physics.Raycast(chest, dir, out RaycastHit face, radius + ProbeAhead + 0.05f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore)
                || face.collider != top.collider)
            {
                return false;
            }

            Vector3 into = new Vector3(-face.normal.x, 0f, -face.normal.z).normalized;
            if (Vector3.Angle(dir, into) > MaxAngleDegrees)
            {
                return false;
            }

            float over = face.distance * Vector3.Dot(dir, into) + radius + ClimbRules.PastEdgeMargin;
            Vector3 up = Vector3.up * (ledgeY + Physics.defaultContactOffset - feet.y);
            Vector3 along = into * over;
            if (!HasRoom(feet + up + along) || !HasRoom(feet + up))
            {
                return false;
            }

            ledge = top.collider.transform;
            startLocal = ledge.InverseTransformPoint(feet);
            rise = ledge.InverseTransformVector(up);
            forward = ledge.InverseTransformVector(along);
            entry = ClimbRules.EntrySeconds(ledgeY - feet.y);
            ClipSeconds = entry;
            IsClimbing = true;
            wasStanding = controller.Posture == Posture.Stand;
            wasGravity = controller.Rigid.useGravity;
            controller.Rigid.useGravity = false;
            controller.PostureState.Set(Posture.Crouch);
            return true;
        }

        /// <summary>One physics step of the climb.</summary>
        public void Step(float dt)
        {
            if (ledge == null)
            {
                Cancel();
                return;
            }

            ClipSeconds += dt;
            Vector3 local = startLocal + rise * ClimbRules.Rise(ClipSeconds, entry) + forward * ClimbRules.Forward(ClipSeconds);
            Vector3 wanted = ledge.TransformPoint(local);
            controller.Rigid.linearVelocity = (wanted - controller.Rigid.position) / dt;
            if (ClipSeconds >= ClimbRules.ClipSeconds)
            {
                Finish();
            }
        }

        /// <summary>Hands off (grabbed, out, a round reset): gravity takes over where the body is.</summary>
        public void Cancel()
        {
            if (!IsClimbing)
            {
                return;
            }

            IsClimbing = false;
            controller.Rigid.useGravity = wasGravity;
            if (wasStanding)
            {
                controller.PostureState.Set(Posture.Stand);
            }
        }

        private void Finish()
        {
            Vector3 v = controller.Rigid.linearVelocity;
            Cancel();
            // Standing on the block now: what is left is the block's own motion, which the legs take from here.
            controller.Rigid.linearVelocity = new Vector3(0f, Mathf.Min(0f, v.y), 0f);
        }

        /// <summary>Only what does not move: a loose prop would turn over under the hands.</summary>
        private static bool IsFixed(Collider collider)
        {
            return collider.attachedRigidbody == null || collider.attachedRigidbody.isKinematic;
        }

        private bool HasRoom(Vector3 feet)
        {
            float radius = controller.Body.Radius;
            float height = Mathf.Max(controller.Body.CrouchHeight, radius * 2f);
            Vector3 low = feet + Vector3.up * (radius + 0.02f);
            Vector3 high = feet + Vector3.up * (height - radius);
            foreach (Collider each in Physics.OverlapCapsule(low, high, radius, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore))
            {
                if (!each.transform.IsChildOf(transform))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
