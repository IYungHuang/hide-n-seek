using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The oni's head follows where its rules say it looks (<see cref="OniController.SightDirection"/>), never the other way round
    /// (the user's pick, 2026-11-02, "頭跟著視線轉"; D-039: looks only, nothing here is read by a rule, and the cone and the floor fan
    /// are not delayed by it). It writes bones after the Animator in LateUpdate (Unity's Humanoid look-at has a muscle-clamp and a
    /// body weight whose split cannot be stated in degrees, so the split of <see cref="HeadTurn"/> is applied directly).
    /// Each frame: the wanted yaw (the sight, held within <see cref="HeadTurn.TotalRange"/> of the pelvis) is followed by a smoothed
    /// look yaw at <see cref="HeadTurn.Step"/>'s human head speed; the head's own yaw after the clip is measured from the bone, and
    /// the difference (times the weight) is shared out to the head, neck and spine bones as turns about the vertical, top of the
    /// trunk first. The clip's own pitch and roll stay. Closed loop: the measure is taken after the Animator wrote, so nothing builds
    /// up if the Animator does not rewrite a frame. While an authored performance plays (a roar, an attack, a crawl, a hold, a stun)
    /// the weight fades out (<see cref="HeadTurn.FadeOutSeconds"/>) and back (<see cref="HeadTurn.FadeInSeconds"/>) so the clip keeps its head.
    /// </summary>
    public sealed class OniHeadLook : MonoBehaviour
    {
        private static readonly int LocomotionId = Animator.StringToHash("Locomotion");

        private OniController oni;
        private Animator animator;
        private Transform head;
        private Transform neck;
        private readonly Transform[] trunk = new Transform[3];
        private int trunkCount;
        private Vector3 headForwardLocal = Vector3.forward;
        private bool started;

        /// <summary>The yaw (degrees, world) the head is being turned toward right now: the sight, delayed by the head's speed.</summary>
        public float LookYaw { get; private set; }

        /// <summary>1 = the look drives the head, 0 = the clip's own head (an authored performance).</summary>
        public float Weight { get; private set; } = 1f;

        /// <summary>Turns the look-at off entirely (tests that compare against the plain clip).</summary>
        public bool Disabled { get; set; }

        /// <summary>Degrees per second the look yaw moved on the last frame (for tests of the speed cap).</summary>
        public float LastTurnSpeed { get; private set; }

        /// <summary>The look-at is faded out by an authored performance (see the class text).</summary>
        public bool Authored { get; private set; }

        public static OniHeadLook Attach(Animator animator, OniController oni)
        {
            if (animator == null)
            {
                return null;
            }

            OniHeadLook look = animator.GetComponent<OniHeadLook>();
            if (look == null)
            {
                look = animator.gameObject.AddComponent<OniHeadLook>();
            }

            look.Setup(animator, oni);
            return look;
        }

        private void Setup(Animator target, OniController controller)
        {
            animator = target;
            oni = controller;
            head = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            neck = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Neck) : null;
            trunkCount = 0;
            if (animator.isHuman)
            {
                foreach (HumanBodyBones bone in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
                {
                    Transform t = animator.GetBoneTransform(bone);
                    if (t != null)
                    {
                        trunk[trunkCount++] = t;
                    }
                }
            }

            if (head != null)
            {
                // The model's forward against the head bone, taken in the pose the model stands in before the Animator first runs.
                headForwardLocal = Quaternion.Inverse(head.rotation) * transform.forward;
            }

            started = false;
        }

        /// <summary>The head's forward, flat and unit, in the world (the bone after the clip and the look).</summary>
        public Vector3 HeadForward
        {
            get
            {
                if (head == null)
                {
                    return transform.forward;
                }

                Vector3 f = head.rotation * headForwardLocal;
                f.y = 0f;
                return f.sqrMagnitude > 1e-6f ? f.normalized : transform.forward;
            }
        }

        private static float YawOf(Vector3 flat)
        {
            return Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        }

        private bool PerformanceOn()
        {
            if (oni != null && (oni.IsGrabbing || oni.IsStunned))
            {
                return true;
            }

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (animator.IsInTransition(0) || state.shortNameHash != LocomotionId)
            {
                return true;
            }

            for (int i = 1; i < animator.layerCount; i++)
            {
                if (animator.GetLayerWeight(i) > 0.001f)
                {
                    return true;
                }
            }

            return false;
        }

        private void LateUpdate()
        {
            if (head == null || animator == null || oni == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            Vector3 sight = oni.SightDirection;
            float pelvisYaw = oni.transform.eulerAngles.y;
            float wanted = HeadTurn.ClampToPelvis(pelvisYaw, YawOf(sight));
            if (!started)
            {
                LookYaw = wanted;
                started = true;
            }

            float before = LookYaw;
            LookYaw = HeadTurn.Step(LookYaw, wanted, dt);
            LastTurnSpeed = dt > 0f ? Mathf.Abs(HeadTurn.DeltaAngle(before, LookYaw)) / dt : 0f;
            // The delayed look is held within range of the pelvis as the body turns under it.
            LookYaw = HeadTurn.ClampToPelvis(pelvisYaw, LookYaw);

            Authored = Disabled || PerformanceOn();
            Weight = HeadTurn.FadeWeight(Weight, Authored, dt);
            if (Weight <= 0f)
            {
                return;
            }

            float turn = HeadTurn.DeltaAngle(YawOf(HeadForward), LookYaw) * Weight;
            if (Mathf.Abs(turn) < 1e-3f)
            {
                return;
            }

            HeadTurn.Share(turn, out float headTurn, out float neckTurn, out float thoracicTurn);
            // Top of the trunk first: a bone turned about its own origin carries every bone under it, so the turns add up.
            for (int i = 0; i < trunkCount; i++)
            {
                Turn(trunk[i], thoracicTurn / trunkCount);
            }

            if (neck != null)
            {
                Turn(neck, neckTurn);
            }
            else
            {
                headTurn += neckTurn;
            }

            Turn(head, headTurn);
        }

        private static void Turn(Transform bone, float degrees)
        {
            bone.rotation = Quaternion.AngleAxis(degrees, Vector3.up) * bone.rotation;
        }
    }
}
