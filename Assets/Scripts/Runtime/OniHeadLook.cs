using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The oni's head follows where its rules say it looks (<see cref="OniController.SightDirection"/>), never the other way round
    /// (the user's pick, 2026-11-02, "頭跟著視線轉"; D-039: looks only, nothing here is read by a rule, and the cone and the floor fan
    /// are not delayed by it). It writes bones after the Animator in LateUpdate (Unity's Humanoid look-at has a muscle-clamp and a
    /// body weight whose split cannot be stated in degrees, so the split of <see cref="HeadTurn"/> is applied directly).
    /// Each frame: the wanted yaw (the sight, held within <see cref="HeadTurn.RangeFor"/> of the pelvis) is followed by a smoothed
    /// look yaw at <see cref="HeadTurn.Step"/>'s human head speed; the face's own yaw after the clip is measured from the bones (the
    /// head bone, or for a face skinned partly to the chest, <see cref="FaceShareOfHead"/> of the head and the rest of the chest), and
    /// the difference (times the weight) is shared out to the head, neck and spine bones as turns about the vertical, top of the
    /// trunk first, so the face, not the head bone inside it, ends on the sight (the trunk makes up what a helmet does not show). The clip's own pitch and roll stay. Closed loop: the measure is taken after the Animator wrote, so nothing builds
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
        private float trunkVelocity;

        /// <summary>The trunk's part of the look's turn this frame (degrees): it lags the head and settles on its share.</summary>
        public float TrunkTurn;
        private Vector3 headForwardLocal = Vector3.forward;
        private Transform chest;
        private Vector3 chestForwardLocal = Vector3.forward;
        private bool started;

        /// <summary>How much of the head bone's turn the face shows (the rest follows the top of the trunk): 1 for a plain head.</summary>
        public float FaceShareOfHead { get; set; } = 1f;

        /// <summary>How far this kind turns through the neck and the trunk (settable for tests).</summary>
        public HeadTurnRanges Ranges { get; set; } = HeadTurn.Human;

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

        public static OniHeadLook Attach(Animator animator, OniController oni, float faceShareOfHead = 1f) =>
            Attach(animator, oni, faceShareOfHead, HeadTurn.Human);

        /// <summary><see cref="Attach(Animator, OniController, float)"/> with the kind's own neck and trunk ranges (<c>OniLook.HeadRanges</c>).</summary>
        public static OniHeadLook Attach(Animator animator, OniController oni, float faceShareOfHead, HeadTurnRanges ranges)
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

            look.FaceShareOfHead = Mathf.Clamp01(faceShareOfHead);
            look.Ranges = ranges;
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

            // The bone the neck hangs from is the one a face skinned partly to the chest follows (the heavy rig's Chest is not a
            // humanoid bone: the avatar maps only its Spine, and the Chest rides on it).
            chest = neck != null ? neck.parent : trunkCount > 0 ? trunk[trunkCount - 1] : null;
            if (chest != null)
            {
                chestForwardLocal = Quaternion.Inverse(chest.rotation) * transform.forward;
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

        /// <summary>The face's forward, flat and unit, in the world: <see cref="FaceShareOfHead"/> of the head's turn on the chest's.</summary>
        public Vector3 FaceForward
        {
            get
            {
                float yaw = FaceYaw();
                return new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));
            }
        }

        private float FaceYaw()
        {
            float headYaw = YawOf(HeadForward);
            if (chest == null || FaceShareOfHead >= 1f)
            {
                return headYaw;
            }

            Vector3 c = chest.rotation * chestForwardLocal;
            c.y = 0f;
            float chestYaw = c.sqrMagnitude > 1e-6f ? YawOf(c.normalized) : headYaw;
            return chestYaw + FaceShareOfHead * HeadTurn.DeltaAngle(chestYaw, headYaw);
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

            // The roar layer is an authored head performance; the door push layer is not (its mask has no head or neck, so the look keeps them).
            int roar = animator.GetLayerIndex("UpperBody");
            return roar > 0 && animator.GetLayerWeight(roar) > 0.001f;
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
            float range = Ranges.RangeFor(FaceShareOfHead);
            float wanted = HeadTurn.ClampToPelvis(pelvisYaw, YawOf(sight), range);
            if (!started)
            {
                LookYaw = wanted;
                started = true;
            }

            float before = LookYaw;
            LookYaw = HeadTurn.Step(LookYaw, wanted, dt);
            LastTurnSpeed = dt > 0f ? Mathf.Abs(HeadTurn.DeltaAngle(before, LookYaw)) / dt : 0f;
            // The delayed look is held within range of the pelvis as the body turns under it.
            LookYaw = HeadTurn.ClampToPelvis(pelvisYaw, LookYaw, range);

            Authored = Disabled || PerformanceOn();
            Weight = HeadTurn.FadeWeight(Weight, Authored, dt);
            if (Weight <= 0f)
            {
                TrunkTurn = 0f;
                trunkVelocity = 0f;
                return;
            }

            float turn = HeadTurn.DeltaAngle(FaceYaw(), LookYaw) * Weight;
            if (Mathf.Abs(turn) < 1e-3f)
            {
                return;
            }

            // The head leads and the trunk follows (HeadTurn.FollowTrunk); the neck takes the rest, within its range. While an authored
            // upper-body pose holds the trunk (the one-handed barge turns it 30 degrees so the shoulder leads), the look leaves the
            // trunk to it and turns only the neck and head, as far as they go (a person shouldering a door keeps the twist and looks
            // ahead with the neck); left to the look, the trunk was turned back and the pushing hand swung out to the side.
            float hold = TrunkHeldByPose();
            HeadTurn.FollowTrunk(ref TrunkTurn, ref trunkVelocity, HeadTurn.TrunkShare(turn, FaceShareOfHead, Ranges) * (1f - hold), dt);
            float thoracicTurn = TrunkTurn;
            HeadTurn.Split(turn, FaceShareOfHead, ref thoracicTurn, out float headTurn, out float neckTurn, Ranges);
            thoracicTurn = Mathf.Lerp(thoracicTurn, TrunkTurn, hold);
            if (thoracicTurn != TrunkTurn)
            {
                trunkVelocity = 0f;
                TrunkTurn = thoracicTurn;
            }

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

        /// <summary>How much an authored upper-body pose holds the trunk now: the door push layer's weight (0 without one).</summary>
        private float TrunkHeldByPose()
        {
            int push = animator.GetLayerIndex("PushDoor");
            return push > 0 ? Mathf.Clamp01(animator.GetLayerWeight(push)) : 0f;
        }

        private static void Turn(Transform bone, float degrees)
        {
            bone.rotation = Quaternion.AngleAxis(degrees, Vector3.up) * bone.rotation;
        }
    }
}
