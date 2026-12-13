using UnityEngine;

namespace CharacterFactory.Unity
{
    /// <summary>
    /// Drives the Canonical Humanoid v1 helper bones after the Animator, IK and head-look have posed the body and before spring bones
    /// read it (execution order 160). Every frame starts from the captured bind pose, so nothing accumulates:
    /// <list type="bullet">
    /// <item><c>ForeArmTwist_L/R</c>: +0.60 of the hand's axial twist about the forearm (swing-twist decomposition).</item>
    /// <item><c>UpperArmTwist_L/R</c>: -0.55 counter-twist of the upper arm's own axial twist (no candy-wrapper deltoid).</item>
    /// <item><c>Helper_Pauldron_L/R</c>: 45 % of the upper arm's swing only (0 % twist), clamped to 35 degrees.</item>
    /// <item><c>Helper_Helmet</c>: 40 % of the head's turn relative to <c>Spine_03</c>, clamped to 30 degrees.</item>
    /// </list>
    /// The Blender A5 ROM gate runs the same math in Python, so the deformation it checks is the one seen at runtime.
    /// </summary>
    [DefaultExecutionOrder(160)]
    [DisallowMultipleComponent]
    public sealed class PostAnimatorRigDriver : MonoBehaviour
    {
        public const float ForeArmTwistWeight = 0.60f;
        public const float UpperArmTwistWeight = -0.55f;
        public const float PauldronSwingWeight = 0.45f;
        public const float PauldronMaxAngle = 35f;
        public const float HelmetFollowWeight = 0.40f;
        public const float HelmetMaxAngle = 30f;
        const float SingularityEpsilon = 1e-12f;

        [System.Serializable]
        public sealed class ArmChain
        {
            public Transform upperArm;
            public Transform lowerArm;
            public Transform hand;
            public Transform upperArmTwist;
            public Transform foreArmTwist;
            public Transform pauldron;

            [System.NonSerialized] public Quaternion upperRest, handRest, upperTwistRest, foreTwistRest, pauldronRest;
            [System.NonSerialized] public Vector3 upperAxis, foreAxisInLower, foreAxisInHand;
            [System.NonSerialized] public bool ready;
        }

        [Tooltip("Root searched by AutoBind; defaults to this transform.")]
        public Transform searchRoot;
        public ArmChain left = new ArmChain();
        public ArmChain right = new ArmChain();
        public Transform spine03;
        public Transform head;
        public Transform helmet;

        [Range(0f, 1f)] public float foreArmTwistWeight = ForeArmTwistWeight;
        [Range(-1f, 0f)] public float upperArmTwistWeight = UpperArmTwistWeight;
        [Range(0f, 1f)] public float pauldronSwingWeight = PauldronSwingWeight;
        [Range(0f, 90f)] public float pauldronMaxAngle = PauldronMaxAngle;
        [Range(0f, 1f)] public float helmetFollowWeight = HelmetFollowWeight;
        [Range(0f, 90f)] public float helmetMaxAngle = HelmetMaxAngle;

        Quaternion headRestInSpine, helmetRest;
        bool helmetReady;

        void Reset()
        {
            AutoBind();
        }

        void Awake()
        {
            if (left.upperArm == null && right.upperArm == null && head == null)
                AutoBind();
            CaptureRest();
        }

        /// <summary>Finds the canonical bones under <see cref="searchRoot"/> (or this transform) by name. Returns how many were found.</summary>
        public int AutoBind()
        {
            Transform root = searchRoot != null ? searchRoot : transform;
            int found = 0;
            found += BindSide(root, left, "L");
            found += BindSide(root, right, "R");
            spine03 = FindBone(root, "Spine_03");
            head = FindBone(root, "Head");
            helmet = FindBone(root, "Helper_Helmet");
            found += (spine03 != null ? 1 : 0) + (head != null ? 1 : 0) + (helmet != null ? 1 : 0);
            return found;
        }

        static int BindSide(Transform root, ArmChain c, string side)
        {
            c.upperArm = FindBone(root, "UpperArm_" + side);
            c.lowerArm = FindBone(root, "LowerArm_" + side);
            c.hand = FindBone(root, "Hand_" + side);
            c.upperArmTwist = FindBone(root, "UpperArmTwist_" + side);
            c.foreArmTwist = FindBone(root, "ForeArmTwist_" + side);
            c.pauldron = FindBone(root, "Helper_Pauldron_" + side);
            int n = 0;
            foreach (Transform t in new[] { c.upperArm, c.lowerArm, c.hand, c.upperArmTwist, c.foreArmTwist, c.pauldron })
                if (t != null) n++;
            return n;
        }

        /// <summary>Depth-first search for a bone named <paramref name="boneName"/>, also matching namespaced names ("rig:Head", "Armature|Head").</summary>
        public static Transform FindBone(Transform root, string boneName)
        {
            if (root == null) return null;
            if (NameMatches(root.name, boneName)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform hit = FindBone(root.GetChild(i), boneName);
                if (hit != null) return hit;
            }
            return null;
        }

        static bool NameMatches(string name, string boneName)
        {
            if (name == boneName) return true;
            return name.EndsWith(boneName) && name.Length > boneName.Length &&
                   (name[name.Length - boneName.Length - 1] == ':' || name[name.Length - boneName.Length - 1] == '|');
        }

        /// <summary>Stores the bind pose. Call while the skeleton is in its import (A-Pose) pose, e.g. in Awake before the Animator runs.</summary>
        public void CaptureRest()
        {
            CaptureArm(left);
            CaptureArm(right);
            helmetReady = spine03 != null && head != null && helmet != null;
            if (helmetReady)
            {
                headRestInSpine = Quaternion.Inverse(spine03.rotation) * head.rotation;
                helmetRest = helmet.localRotation;
            }
        }

        static void CaptureArm(ArmChain c)
        {
            c.ready = c.upperArm != null && c.lowerArm != null && c.hand != null;
            if (!c.ready) return;
            c.upperRest = c.upperArm.localRotation;
            c.handRest = c.hand.localRotation;
            c.upperAxis = SafeAxis(c.lowerArm.localPosition);
            c.foreAxisInLower = SafeAxis(c.hand.localPosition);
            c.foreAxisInHand = Quaternion.Inverse(c.handRest) * c.foreAxisInLower;
            if (c.upperArmTwist != null) c.upperTwistRest = c.upperArmTwist.localRotation;
            if (c.foreArmTwist != null) c.foreTwistRest = c.foreArmTwist.localRotation;
            if (c.pauldron != null) c.pauldronRest = c.pauldron.localRotation;
        }

        static Vector3 SafeAxis(Vector3 v)
        {
            return v.sqrMagnitude > 1e-12f ? v.normalized : Vector3.up;
        }

        void LateUpdate()
        {
            DriveArm(left);
            DriveArm(right);
            DriveHelmet();
        }

        void DriveArm(ArmChain c)
        {
            if (!c.ready) return;
            if (c.foreArmTwist != null)
            {
                Quaternion handDelta = Quaternion.Inverse(c.handRest) * c.hand.localRotation;
                float wrist = TwistAngle(handDelta, c.foreAxisInHand);
                c.foreArmTwist.localRotation = Quaternion.AngleAxis(foreArmTwistWeight * wrist, c.foreAxisInLower) * c.foreTwistRest;
            }

            Quaternion upperDelta = Quaternion.Inverse(c.upperRest) * c.upperArm.localRotation;
            if (c.upperArmTwist != null)
            {
                float upper = TwistAngle(upperDelta, c.upperAxis);
                c.upperArmTwist.localRotation = Quaternion.AngleAxis(upperArmTwistWeight * upper, c.upperAxis) * c.upperTwistRest;
            }

            if (c.pauldron != null)
            {
                Quaternion follow = ScaledSwing(upperDelta, c.upperAxis, pauldronSwingWeight, pauldronMaxAngle);
                c.pauldron.localRotation = c.upperRest * follow * Quaternion.Inverse(c.upperRest) * c.pauldronRest;
            }
        }

        void DriveHelmet()
        {
            if (!helmetReady) return;
            Quaternion rel = Quaternion.Inverse(spine03.rotation * headRestInSpine) * head.rotation;
            Quaternion follow = ScaledRotation(rel, helmetFollowWeight, helmetMaxAngle);
            helmet.localRotation = Quaternion.Inverse(rel) * follow * helmetRest;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Pure math (public for EditMode tests; mirrored 1:1 by the Python ROM gate).
        // ---------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Swing-twist decomposition of <paramref name="q"/> about the unit <paramref name="axis"/>: q = swing * twist.
        /// At the 180 degree swing singularity (w and the axial part both ~0) the twist is undefined and taken as identity.
        /// </summary>
        public static void SwingTwist(Quaternion q, Vector3 axis, out Quaternion swing, out Quaternion twist)
        {
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            float p = q.x * axis.x + q.y * axis.y + q.z * axis.z;
            float n2 = p * p + q.w * q.w;
            if (n2 < SingularityEpsilon)
            {
                twist = Quaternion.identity;
            }
            else
            {
                float inv = 1f / Mathf.Sqrt(n2);
                twist = new Quaternion(axis.x * p * inv, axis.y * p * inv, axis.z * p * inv, q.w * inv);
            }
            swing = q * Quaternion.Inverse(twist);
        }

        /// <summary>Signed twist angle in degrees (-180..180] of <paramref name="q"/> about the unit <paramref name="axis"/>; 0 at the singularity.</summary>
        public static float TwistAngle(Quaternion q, Vector3 axis)
        {
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            float p = q.x * axis.x + q.y * axis.y + q.z * axis.z;
            if (p * p + q.w * q.w < SingularityEpsilon) return 0f;
            return 2f * Mathf.Atan2(p, q.w) * Mathf.Rad2Deg;
        }

        /// <summary>The swing part of <paramref name="q"/> (twist about <paramref name="axis"/> removed), scaled by <paramref name="weight"/> and clamped to <paramref name="maxAngle"/> degrees.</summary>
        public static Quaternion ScaledSwing(Quaternion q, Vector3 axis, float weight, float maxAngle)
        {
            SwingTwist(q, axis, out Quaternion swing, out _);
            return ScaledRotation(swing, weight, maxAngle);
        }

        /// <summary>The rotation <paramref name="q"/> with its angle scaled by <paramref name="weight"/> and clamped to <paramref name="maxAngle"/> degrees (same axis).</summary>
        public static Quaternion ScaledRotation(Quaternion q, float weight, float maxAngle)
        {
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            Vector3 v = new Vector3(q.x, q.y, q.z);
            float s = v.magnitude;
            if (s < 1e-7f) return Quaternion.identity;
            float angle = 2f * Mathf.Atan2(s, q.w) * Mathf.Rad2Deg;
            float target = Mathf.Min(angle * weight, maxAngle);
            return Quaternion.AngleAxis(target, v / s);
        }
    }
}
