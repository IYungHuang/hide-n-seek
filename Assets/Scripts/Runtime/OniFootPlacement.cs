using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The feet stand on the ground under them (the user's report, 2026-11-03: a heavy oni walking onto the fallen door frame walked
    /// on air). The body is one capsule (D-061): it rides up a step or lies across the frame's bars, while the clip's feet walk a flat
    /// floor at the capsule's bottom. Each frame, in the Animator's IK pass, each foot is moved up or down by how far the ground
    /// under it (a ray straight down) lies from the capsule's bottom, the swing's own lift kept; when both feet are below, the body
    /// sinks with the lower one (up to <see cref="MaxDrop"/>), smoothed, so the legs reach. Looks only (D-039): nothing reads a bone.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class OniFootPlacement : MonoBehaviour
    {
        /// <summary>The highest ground a foot is lifted onto: a step (<see cref="RigidCharacter.MaxStep"/>).</summary>
        public const float MaxLift = RigidCharacter.MaxStep;

        /// <summary>The deepest the body sinks to reach lower ground (m), and how deep a foot reaches below the capsule's bottom.</summary>
        public const float MaxDrop = 0.4f;

        /// <summary>How fast the body's sink follows (1/s): a stride's worth, so it does not bob with each foot.</summary>
        public const float SinkRate = 10f;

        private Animator animator;
        private OniController oni;
        private float sink;
        private readonly RaycastHit[] hits = new RaycastHit[8];

        /// <summary>The ground under each foot against the capsule's bottom (m, last frame), and the body's sink; for tests.</summary>
        public float LeftDelta { get; private set; }
        public float RightDelta { get; private set; }
        public float Sink => sink;

        public static OniFootPlacement Attach(Animator target, OniController controller)
        {
            if (target == null || !target.isHuman)
            {
                return null;
            }

            OniFootPlacement placement = target.GetComponent<OniFootPlacement>();
            if (placement == null)
            {
                placement = target.gameObject.AddComponent<OniFootPlacement>();
            }

            placement.animator = target;
            placement.oni = controller;
            return placement;
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0 || animator == null)
            {
                return;
            }

            float floor = transform.position.y;
            Vector3 left = animator.GetIKPosition(AvatarIKGoal.LeftFoot);
            Vector3 right = animator.GetIKPosition(AvatarIKGoal.RightFoot);
            LeftDelta = GroundBelow(left, floor) - floor;
            RightDelta = GroundBelow(right, floor) - floor;
            float wanted = Mathf.Clamp(Mathf.Min(LeftDelta, RightDelta, 0f), -MaxDrop, 0f);
            sink = Mathf.Lerp(sink, wanted, 1f - Mathf.Exp(-SinkRate * Time.deltaTime));
            animator.bodyPosition += Vector3.up * sink;
            Place(AvatarIKGoal.LeftFoot, left, LeftDelta);
            Place(AvatarIKGoal.RightFoot, right, RightDelta);
        }

        private void Place(AvatarIKGoal goal, Vector3 animated, float delta)
        {
            animator.SetIKPosition(goal, animated + Vector3.up * delta);
            animator.SetIKPositionWeight(goal, 1f);
        }

        /// <summary>The height of the ground straight under <paramref name="foot"/>, between a step above and <see cref="MaxDrop"/> below the capsule's bottom; the bottom itself when nothing is there.</summary>
        private float GroundBelow(Vector3 foot, float floor)
        {
            Vector3 from = new Vector3(foot.x, floor + MaxLift + 0.1f, foot.z);
            float reach = MaxLift + 0.1f + MaxDrop;
            int count = Physics.RaycastNonAlloc(from, Vector3.down, hits, reach, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                Collider c = hits[i].collider;
                if (c == null || c.GetComponentInParent<OniController>() != null || c.GetComponentInParent<PlayerController>() != null)
                {
                    continue;
                }

                // A door leaf or anything that moves is not ground to stand on.
                if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic)
                {
                    continue;
                }

                best = Mathf.Max(best, hits[i].point.y);
            }

            return float.IsNegativeInfinity(best) ? floor : Mathf.Clamp(best, floor - MaxDrop, floor + MaxLift);
        }
    }
}
