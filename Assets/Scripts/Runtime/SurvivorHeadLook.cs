using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The survivor's head follows the view while the body is held square to a wall (back-to-the-wall mode, the user's pick of
    /// 2026-12-05: the head and face turn with the camera, and the oni's <see cref="OniHeadLook"/> split is shared). Only this mode
    /// drives it: everywhere else the body already turns with the view and the clip keeps its head. Looks only: no rule reads it.
    /// Driven by <see cref="PlayerBodyView"/> after it has placed the body (the bones are written after the Animator).
    /// </summary>
    public sealed class SurvivorHeadLook
    {
        private readonly Transform head;
        private readonly Transform neck;
        private readonly Transform[] trunk;
        private readonly Vector3 headForwardLocal;
        private float lookYaw;
        private float trunkTurn;
        private float trunkVelocity;
        private bool started;

        /// <summary>1 = the look drives the head, 0 = the clip's own head.</summary>
        public float Weight { get; private set; }

        /// <summary>The yaw (degrees, world) the face is being turned toward, the view delayed by the head's speed (for tests).</summary>
        public float LookYaw => lookYaw;

        public SurvivorHeadLook(Animator animator, Transform head, Transform[] trunk, Vector3 headForwardLocal)
        {
            this.head = head;
            neck = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Neck) : null;
            this.trunk = trunk ?? new Transform[0];
            this.headForwardLocal = headForwardLocal;
        }

        /// <summary>The face's yaw now (degrees, world), after the clip and any turn: where the face really points.</summary>
        public float FaceYawNow()
        {
            Vector3 face = head.rotation * headForwardLocal;
            return Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Turns the face toward <paramref name="bodyYaw"/> + <paramref name="offset"/> (degrees, world) while <paramref name="on"/>,
        /// and fades back to the clip's head when it is not.
        /// </summary>
        public void Apply(float bodyYaw, float offset, bool on, float dt)
        {
            if (head == null || dt <= 0f)
            {
                return;
            }

            Vector3 face = head.rotation * headForwardLocal;
            face.y = 0f;
            if (face.sqrMagnitude < 1e-6f)
            {
                return;
            }

            float faceYaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
            float range = HeadTurn.Human.RangeFor(1f);
            float wanted = on ? HeadTurn.ClampToPelvis(bodyYaw, bodyYaw + offset, range) : faceYaw;
            if (!started)
            {
                lookYaw = faceYaw;
                started = true;
            }

            lookYaw = HeadTurn.Step(lookYaw, wanted, dt);
            lookYaw = HeadTurn.ClampToPelvis(bodyYaw, lookYaw, range);
            Weight = HeadTurn.FadeWeight(Weight, !on, dt);
            if (Weight <= 0f)
            {
                trunkTurn = 0f;
                trunkVelocity = 0f;
                started = false;
                return;
            }

            float turn = HeadTurn.DeltaAngle(faceYaw, lookYaw) * Weight;
            if (Mathf.Abs(turn) < 1e-3f)
            {
                return;
            }

            HeadTurn.FollowTrunk(ref trunkTurn, ref trunkVelocity, HeadTurn.TrunkShare(turn, 1f, HeadTurn.Human), dt);
            float thoracic = trunkTurn;
            HeadTurn.Split(turn, 1f, ref thoracic, out float headTurn, out float neckTurn, HeadTurn.Human);
            for (int i = 0; i < trunk.Length; i++)
            {
                Turn(trunk[i], thoracic / trunk.Length);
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
