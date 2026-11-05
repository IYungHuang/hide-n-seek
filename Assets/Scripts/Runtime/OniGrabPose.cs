using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// An oni's arms while it holds someone: the authored pose on the Animator layer <see cref="LayerName"/> (at the shoulders, or
    /// reaching up while it hauls someone off a block), and after the Animator each hand goes to the body it holds: the other's
    /// chest (the neck when taken from behind), or the shin while hauling (a two-bone solve on the bones; the bent elbow is the pose's). The arms' own length stops a hand short of what it cannot reach. Looks only (D-039).
    /// </summary>
    public sealed class OniGrabPose : MonoBehaviour
    {
        public const string LayerName = "Grab";
        public const string LegsParameter = "GrabLegs";

        private const float FadeInSeconds = 0.15f;
        private const float FadeOutSeconds = 0.2f;
        private const float LegsSeconds = 0.25f;
        private static readonly int LegsId = Animator.StringToHash(LegsParameter);

        private Animator animator;
        private OniController oni;
        private int layer = -1;
        private float fade;
        private float layerFade;
        private float legs;

        public static OniGrabPose Attach(Animator animator, OniController oni)
        {
            OniGrabPose pose = animator.GetComponent<OniGrabPose>();
            if (pose == null)
            {
                pose = animator.gameObject.AddComponent<OniGrabPose>();
            }

            pose.animator = animator;
            pose.oni = oni;
            pose.layer = animator.GetLayerIndex(LayerName);
            return pose;
        }

        public void Tick(float dt)
        {
            if (layer < 0 || animator == null)
            {
                return;
            }

            PlayerRig held = oni != null ? oni.Holding : null;
            // The hands are gone the moment the body goes down: the eyes fall through where the chest was.
            bool down = held != null && held.Grab != null && held.Grab.IsKnockedDown;
            bool holding = held != null && oni.IsGrabbing && !oni.IsStunned && !down;
            fade = down ? 0f : Mathf.MoveTowards(fade, holding ? 1f : 0f, dt / (holding ? FadeInSeconds : FadeOutSeconds));
            // A drag's tell is a whole-body clip with arms of its own, so the arms' layer stands aside; the hands stay on the body all the same.
            bool layered = holding && !oni.Hunched;
            layerFade = down ? 0f : Mathf.MoveTowards(layerFade, layered ? 1f : 0f, dt / (layered ? FadeInSeconds : FadeOutSeconds));
            bool high = holding && held.Grab != null && held.Grab.IsPullingDown;
            legs = Mathf.MoveTowards(legs, high ? 1f : 0f, dt / LegsSeconds);
            animator.SetLayerWeight(layer, layerFade);
            animator.SetFloat(LegsId, legs);
            UpdatePartners(holding ? held : null);
        }

        private void UpdatePartners(PlayerRig held)
        {
            if (held == partnerRig)
            {
                return;
            }

            ownParts ??= animator.GetComponentInParent<BodyParts>() ?? animator.GetComponentInChildren<BodyParts>();
            if (partner != null)
            {
                partner.GripPartner = null;
            }

            partnerRig = held;
            partner = held != null ? held.GetComponentInChildren<BodyParts>() : null;
            if (partner != null)
            {
                partner.GripPartner = ownParts;
            }

            if (ownParts != null)
            {
                ownParts.GripPartner = partner;
            }
        }

        private BodyParts ownParts;
        private BodyParts partner;
        private PlayerRig partnerRig;

        private void LateUpdate()
        {
            if (animator == null || fade <= 0f)
            {
                return;
            }

            PlayerRig held = oni != null ? oni.Holding : null;
            if (held == null)
            {
                return;
            }

            // Face to face the oni's left hand is on the other's right side.
            Solve(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, Target(held, 1f));
            Solve(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, Target(held, -1f));
        }

        private void Solve(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, Vector3 target)
        {
            Transform handBone = animator.GetBoneTransform(hand);
            Transform upperBone = animator.GetBoneTransform(upper);
            Transform lowerBone = animator.GetBoneTransform(lower);
            if (handBone != null && upperBone != null && lowerBone != null)
            {
                PlayerBodyView.SolveTwoBone(upperBone, lowerBone, handBone, Vector3.Lerp(handBone.position, target, fade));
            }
        }

        /// <summary>
        /// Where a hand goes on the held body: on the front of the chest, below the eyes (so it never covers the view of the one held) and
        /// off to one side, or at the shin while hauling. From the body's capsule, not its bones: the held arms are posed for their own view.
        /// </summary>
        private Vector3 Target(PlayerRig held, float side)
        {
            PlayerController body = held.Controller;
            Vector3 feet = body.PhysicalPosition;
            Vector3 toOni = oni.PhysicalPosition - feet;
            toOni.y = 0f;
            toOni = toOni.sqrMagnitude > 1e-4f ? toOni.normalized : Vector3.forward;
            Vector3 across = Vector3.Cross(Vector3.up, toOni);
            // From behind the hands are at the neck, on top of the shoulders; the lens is ahead of them.
            Vector3 chest = held.Grab != null && held.Grab.FromBehind
                ? feet + Vector3.up * body.Body.ShoulderHeight + toOni * NeckBehind + across * side * NeckSide
                : feet + Vector3.up * (body.Body.ShoulderHeight - ChestBelowShoulders) + toOni * body.Body.Radius + across * side * ChestSide;
            Vector3 shin = feet + Vector3.up * ShinHeight + toOni * ShinAhead + across * side * ShinSide;
            return Vector3.Lerp(chest, shin, legs);
        }

        private const float ChestBelowShoulders = 0.2f;
        private const float ChestSide = 0.18f;
        private const float NeckBehind = 0.05f;
        private const float NeckSide = 0.1f;
        private const float ShinHeight = 0.35f;
        private const float ShinAhead = 0.08f;
        private const float ShinSide = 0.1f;
    }
}
