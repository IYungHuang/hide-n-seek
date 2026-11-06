using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public enum BodySide { Centre, Left, Right }

    /// <summary>
    /// One capsule of a drawn character, laid along bones. Only data (D-039, D-060): it is no Collider, PhysX never sees it, and no
    /// rule reads it. Its ends are read from the bones every time they are asked for, so they always follow the animation.
    /// </summary>
    public sealed class BodyPartShape
    {
        public BodyPartKind Kind;
        public BodySide Side;

        /// <summary>The bone the capsule starts at.</summary>
        public Transform StartBone;

        /// <summary>The bone it ends at; null when the end is a point fixed in <see cref="StartBone"/>'s frame (<see cref="TipLocal"/>).</summary>
        public Transform EndBone;
        public Vector3 TipLocal;
        public float Radius;

        /// <summary>0 left arm, 1 right arm, 2 left leg, 3 right leg; -1 for the head and torso, which are only measured, never pushed.</summary>
        public int Limb = -1;

        public Vector3 Start => StartBone.position;
        public Vector3 End => EndBone != null ? EndBone.position : StartBone.TransformPoint(TipLocal);

        /// <summary>The ends as they were at the last <see cref="Refresh"/> (the solver reads bones once a frame, not once a test) and a sphere round the whole capsule.</summary>
        public Vector3 CachedStart;
        public Vector3 CachedEnd;
        public Vector3 CachedCentre;
        public float CachedHalfSpan;

        public void Refresh()
        {
            CachedStart = Start;
            CachedEnd = End;
            CachedCentre = (CachedStart + CachedEnd) * 0.5f;
            CachedHalfSpan = Vector3.Distance(CachedStart, CachedEnd) * 0.5f + Radius;
        }

        /// <summary>True for the parts at the end of a limb (forearm, hand, shin, foot): the ones the solver moves by a two-bone solve (the upper arm is also turned at the shoulder).</summary>
        public bool IsLimbEnd => Kind == BodyPartKind.LowerArm || Kind == BodyPartKind.Hand || Kind == BodyPartKind.LowerLeg || Kind == BodyPartKind.Foot;
    }

    /// <summary>
    /// The capsules of one character's body (D-060): head, torso and, per side, upper and lower arm, hand, upper and lower leg,
    /// foot. Built from the humanoid bones when the model is loaded; <see cref="BodyPartSolver"/> pushes the limbs out of other
    /// bodies and walls after the animation has run. Out of the rules' way: the capsules the rules use stay as they are.
    /// </summary>
    public sealed class BodyParts : MonoBehaviour
    {
        /// <summary>Every character with parts that is switched on.</summary>
        public static readonly List<BodyParts> All = new List<BodyParts>();

        private readonly List<BodyPartShape> parts = new List<BodyPartShape>();
        public IReadOnlyList<BodyPartShape> Parts => parts;

        /// <summary>The character's rules collider, which the parts never push against; null for a model with none.</summary>
        public Collider Own { get; private set; }

        /// <summary>The body this one holds or is held by: their arms may meet (a grip is contact), so the limb push leaves those arms alone.</summary>
        public BodyParts GripPartner { get; set; }

        /// <summary>The door this body's hand lies on (holding it ajar): its leaves do not push the limbs.</summary>
        public Door HeldDoor { get; set; }

        /// <summary>The hips: where the character is, for the range check.</summary>
        public Transform Hips { get; private set; }

        /// <summary>Called after the solver has moved this character's limbs (the player body re-places the held item).</summary>
        public System.Action AfterSolve;

        /// <summary>The four limbs, each as its three bones (upper, lower, end): arms L, R then legs L, R.</summary>
        public readonly Transform[,] LimbBones = new Transform[4, 3];

        /// <summary>The upper part of each limb (upper arm, thigh): the solver turns the shoulder so the upper arm clears what it overlaps; thighs are only an obstacle shape.</summary>
        public readonly BodyPartShape[] LimbUpper = new BodyPartShape[4];

        /// <summary>Whether the solver turns this character's shoulders to clear the upper arms. Off for a body whose arms are solved to targets elsewhere (the player's hands).</summary>
        public bool TurnUpperArms = true;

        /// <summary>The two parts the solver moves per limb: the lower part (forearm, shin) and the end part (hand, foot).</summary>
        public readonly BodyPartShape[,] LimbParts = new BodyPartShape[4, 2];

        public static PartRadii RadiiFor(string prefabKey)
        {
            return prefabKey == OniLooks.StalkerModel ? PartRadii.StalkerOni : PartRadii.HeavyOni;
        }

        /// <summary>Puts parts on the humanoid model at <paramref name="root"/>, sized by <paramref name="radii"/> times the root's own scale.</summary>
        public static BodyParts Attach(GameObject root, PartRadii radii)
        {
            Animator animator = root.GetComponent<Animator>();
            if (animator == null)
            {
                animator = root.GetComponentInChildren<Animator>();
            }

            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                return null;
            }

            BodyParts existing = root.GetComponent<BodyParts>();
            if (existing != null)
            {
                Destroy(existing);
            }

            BodyParts result = root.AddComponent<BodyParts>();
            result.Hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            result.Own = root.GetComponentInParent<CapsuleCollider>();
            Build(animator, radii, root.transform.lossyScale.y, result.parts);
            for (int limb = 0; limb < 4; limb++)
            {
                BodyPartShape upper = result.Find(UpperKind(limb), limb);
                BodyPartShape lower = result.Find(LowerKind(limb), limb);
                BodyPartShape end = result.Find(EndKind(limb), limb);
                if (upper == null || lower == null || end == null)
                {
                    continue;
                }

                result.LimbBones[limb, 0] = upper.StartBone;
                result.LimbBones[limb, 1] = lower.StartBone;
                result.LimbBones[limb, 2] = end.StartBone;
                result.LimbUpper[limb] = upper;
                result.LimbParts[limb, 0] = lower;
                result.LimbParts[limb, 1] = end;
            }

            BodyPartSolver.Ensure();
            return result;
        }

        private static BodyPartKind UpperKind(int limb) => limb < 2 ? BodyPartKind.UpperArm : BodyPartKind.UpperLeg;
        private static BodyPartKind LowerKind(int limb) => limb < 2 ? BodyPartKind.LowerArm : BodyPartKind.LowerLeg;
        private static BodyPartKind EndKind(int limb) => limb < 2 ? BodyPartKind.Hand : BodyPartKind.Foot;

        /// <summary>The part of <paramref name="kind"/> on limb <paramref name="limb"/> (any limb for the head and torso).</summary>
        public BodyPartShape Find(BodyPartKind kind, int limb = -1)
        {
            foreach (BodyPartShape part in parts)
            {
                if (part.Kind == kind && (limb < 0 || part.Limb == limb))
                {
                    return part;
                }
            }

            return null;
        }

        /// <summary>Reads every part's ends from the bones.</summary>
        public void RefreshAll()
        {
            for (int i = 0; i < parts.Count; i++)
            {
                parts[i].Refresh();
            }
        }

        /// <summary>Reads the three parts of one limb again after the solver has moved its bones.</summary>
        public void RefreshLimb(int limb)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].Limb == limb)
                {
                    parts[i].Refresh();
                }
            }
        }

        private void OnEnable()
        {
            if (!All.Contains(this))
            {
                All.Add(this);
            }
        }

        private void OnDisable()
        {
            All.Remove(this);
        }

        /// <summary>Where a hand or foot ends: the middle finger's far joint (the nearest joint the rig has), or the toes.</summary>
        private static Transform FarBone(Animator animator, bool arm, bool left)
        {
            if (!arm)
            {
                return animator.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            }

            Transform bone = animator.GetBoneTransform(left ? HumanBodyBones.LeftMiddleDistal : HumanBodyBones.RightMiddleDistal);
            bone ??= animator.GetBoneTransform(left ? HumanBodyBones.LeftMiddleIntermediate : HumanBodyBones.RightMiddleIntermediate);
            bone ??= animator.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            return bone;
        }

        /// <summary>
        /// The one list of which bone and which bone make which part, shared with <c>BodyMeasure</c>. The head runs from the head
        /// bone up along neck to head for <see cref="PartRadii.HeadLength"/>; a hand ends at the middle finger's far joint and a
        /// foot at the toes; where a model has no such bone the part carries on along its parent's direction.
        /// </summary>
        public static void Build(Animator animator, PartRadii radii, float scale, List<BodyPartShape> into)
        {
            into.Clear();
            Transform Bone(HumanBodyBones id) => animator.GetBoneTransform(id);

            Transform hips = Bone(HumanBodyBones.Hips);
            Transform neck = Bone(HumanBodyBones.Neck) ?? Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine);
            Transform head = Bone(HumanBodyBones.Head);
            if (hips != null && neck != null)
            {
                into.Add(new BodyPartShape { Kind = BodyPartKind.Torso, Side = BodySide.Centre, StartBone = hips, EndBone = neck, Radius = radii.Torso * scale });
            }

            if (head != null)
            {
                Vector3 up = neck != null && neck != head && (head.position - neck.position).sqrMagnitude > 1e-6f ? (head.position - neck.position).normalized : Vector3.up;
                into.Add(new BodyPartShape
                {
                    Kind = BodyPartKind.Head, Side = BodySide.Centre, StartBone = head,
                    TipLocal = head.InverseTransformVector(up * radii.HeadLength * scale), Radius = radii.Head * scale
                });
            }

            for (int limb = 0; limb < 4; limb++)
            {
                bool arm = limb < 2;
                bool left = limb % 2 == 0;
                BodySide side = left ? BodySide.Left : BodySide.Right;
                Transform upper = Bone(arm ? (left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm) : (left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg));
                Transform lower = Bone(arm ? (left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm) : (left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg));
                Transform end = Bone(arm ? (left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand) : (left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot));
                Transform far = FarBone(animator, arm, left);
                if (upper == null || lower == null || end == null)
                {
                    continue;
                }

                into.Add(new BodyPartShape { Kind = UpperKind(limb), Side = side, Limb = limb, StartBone = upper, EndBone = lower, Radius = radii.Of(UpperKind(limb)) * scale });
                into.Add(new BodyPartShape { Kind = LowerKind(limb), Side = side, Limb = limb, StartBone = lower, EndBone = end, Radius = radii.Of(LowerKind(limb)) * scale });
                var tail = new BodyPartShape { Kind = EndKind(limb), Side = side, Limb = limb, StartBone = end, EndBone = far, Radius = radii.Of(EndKind(limb)) * scale };
                if (far == null)
                {
                    // No finger or toe bone: half as long as the lower part's last stretch, straight on for a hand and flat forward for a foot.
                    float stretch = (end.position - lower.position).magnitude * 0.5f;
                    Vector3 along = arm ? (end.position - lower.position).normalized : Vector3.ProjectOnPlane(animator.transform.forward, Vector3.up).normalized;
                    tail.TipLocal = end.InverseTransformVector(along * stretch);
                }

                into.Add(tail);
            }
        }
    }
}
