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

        /// <summary>
        /// The most a knee may bend (degrees between thigh and shin; 0 straight). The heavy oni's walk bends it up to 101 on a flat floor
        /// (measured, <c>FallenFrameWalkShotsTests</c>); placing the feet must not ask for more than a little past that: with one foot
        /// on the fallen frame's bar and the body sunk for the other in the hollow, a knee folded to 175 and tore the armour's cloth.
        /// Past it the body sinks less, and a lower foot may hang a few centimetres above its ground instead.
        /// </summary>
        public const float MaxKneeBend = 110f;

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
            Vector3 leftTarget = left + Vector3.up * LeftDelta;
            Vector3 rightTarget = right + Vector3.up * RightDelta;
            float wanted = Mathf.Clamp(Mathf.Min(LeftDelta, RightDelta, 0f), -MaxDrop, 0f);
            // Never so deep that a foot standing higher would fold its knee past MaxKneeBend.
            wanted = Mathf.Max(wanted, LeastSink(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, leftTarget));
            wanted = Mathf.Max(wanted, LeastSink(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, rightTarget));
            wanted = Mathf.Min(wanted, 0f);
            sink = Mathf.Lerp(sink, wanted, 1f - Mathf.Exp(-SinkRate * Time.deltaTime));
            animator.bodyPosition += Vector3.up * sink;
            // A foot lifted onto higher ground is held below where its knee would pass the limit at this sink.
            Place(AvatarIKGoal.LeftFoot, Capped(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, leftTarget));
            Place(AvatarIKGoal.RightFoot, Capped(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, rightTarget));
        }

        private void Place(AvatarIKGoal goal, Vector3 target)
        {
            animator.SetIKPosition(goal, target);
            animator.SetIKPositionWeight(goal, 1f);
        }

        /// <summary>The closest the hip and the ankle may come with the knee at <see cref="MaxKneeBend"/>, and the hip's place now (before the sink).</summary>
        private bool Leg(HumanBodyBones hipBone, HumanBodyBones kneeBone, HumanBodyBones ankleBone, out Vector3 hip, out float closest)
        {
            Transform h = animator.GetBoneTransform(hipBone), k = animator.GetBoneTransform(kneeBone), a = animator.GetBoneTransform(ankleBone);
            hip = h != null ? h.position : Vector3.zero;
            closest = 0f;
            if (h == null || k == null || a == null)
            {
                return false;
            }

            float thigh = Vector3.Distance(h.position, k.position), shin = Vector3.Distance(k.position, a.position);
            // Law of cosines: the knee's inner angle is 180 minus the bend.
            float inner = (180f - MaxKneeBend) * Mathf.Deg2Rad;
            closest = Mathf.Sqrt(thigh * thigh + shin * shin - 2f * thigh * shin * Mathf.Cos(inner));
            return true;
        }

        /// <summary>The least the body may sink (a negative number, or negative infinity for no limit) so this leg reaches <paramref name="target"/> with its knee within the limit.</summary>
        private float LeastSink(HumanBodyBones hipBone, HumanBodyBones kneeBone, HumanBodyBones ankleBone, Vector3 target)
        {
            if (!Leg(hipBone, kneeBone, ankleBone, out Vector3 hip, out float closest))
            {
                return float.NegativeInfinity;
            }

            Vector2 flat = new Vector2(hip.x - target.x, hip.z - target.z);
            float rise = Mathf.Sqrt(Mathf.Max(0f, closest * closest - flat.sqrMagnitude));
            // The hip, sunk by s, must stay at least `rise` above the ankle: hip.y + s >= target.y + rise.
            return target.y + rise - hip.y;
        }

        /// <summary><paramref name="target"/>, lowered if the hip (after this frame's sink) would be closer to it than the knee's limit allows.</summary>
        private Vector3 Capped(HumanBodyBones hipBone, HumanBodyBones kneeBone, HumanBodyBones ankleBone, Vector3 target)
        {
            if (!Leg(hipBone, kneeBone, ankleBone, out Vector3 hip, out float closest))
            {
                return target;
            }

            hip.y += sink;
            Vector2 flat = new Vector2(hip.x - target.x, hip.z - target.z);
            float rise = Mathf.Sqrt(Mathf.Max(0f, closest * closest - flat.sqrMagnitude));
            target.y = Mathf.Min(target.y, hip.y - rise);
            return target;
        }

        /// <summary>The height of the ground straight under <paramref name="foot"/>, between a step above and <see cref="MaxDrop"/> below the capsule's bottom; the bottom itself when nothing is there.</summary>
        private float GroundBelow(Vector3 foot, float floor)
        {
            Vector3 from = new Vector3(foot.x, floor + MaxLift + 0.1f, foot.z);
            float reach = MaxLift + 0.1f + MaxDrop;
            int count = Physics.RaycastNonAlloc(from, Vector3.down, hits, reach, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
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
