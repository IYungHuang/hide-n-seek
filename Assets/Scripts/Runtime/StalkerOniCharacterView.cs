using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Visual presentation for the Stalker Oni (The Wasteland Biochemist). The legs play what the body does, as the heavy oni's
    /// (<see cref="HeavyOniCharacterView"/>): a direct blend whose weights come from Core <see cref="OniLocomotion.Mix(float, float, OniLocomotion.Speeds)"/>
    /// with the Stalker's measured speeds (its own idle, walk and run; the heavy oni's side steps and backward walk and run, the
    /// user's pick of 2026-11-03), one playback rate for the state (<c>LocoRate</c>), the crawl and attack states, and the heavy
    /// oni's relaxed push pose on the upper body while its hands are on a door (<see cref="OniController.IsPushingDoor"/>).
    /// </summary>
    public sealed class StalkerOniCharacterView : MonoBehaviour, ICharacterView
    {
        private static readonly int IsCrawlingParamId = Animator.StringToHash("IsCrawling");
        private static readonly int DragTellParamId = Animator.StringToHash("DragTell");
        private static readonly int CrackBashParamId = Animator.StringToHash("CrackBash");
        private static readonly int AttackTriggerId = Animator.StringToHash("Attack");
        private static readonly int LocoRateId = Animator.StringToHash("LocoRate");

        /// <summary>Index of the door push layer (<c>CharacterPipeline.BuildStalkerAnimatorController</c>); absent on an older controller.</summary>
        public const int PushLayer = 1;

        /// <summary>Seconds the push layer takes to come in and to go out (the heavy oni's).</summary>
        private const float PushFadeInSeconds = 0.15f;
        private const float PushFadeOutSeconds = 0.20f;

        [SerializeField] private Animator animator;
        private OniController oni;
        private PoseMode lastPoseMode = PoseMode.Patrol;

        /// <summary>The weights set on the last frame; for tests and diagnostics.</summary>
        public OniLocomotion.Weights LastMix { get; private set; }

        /// <summary>The push layer's fade (0 to 1).</summary>
        public float PushFade { get; private set; }

        public void Setup(OniController controller)
        {
            oni = controller;
            if (animator == null)
            {
                animator = GetComponent<Animator>();
            }
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }

            if (animator != null)
            {
                // The clips play in place; where the body goes is the physics' (the loops carry no baked travel, CharacterPipeline).
                animator.applyRootMotion = false;
                // The head follows where the rules say the oni looks (looks only, D-039).
                // The feet stand on the ground under them (steps, the fallen door frame), looks only.
                OniFootPlacement.Attach(animator, controller);
                OniHeadLook.Attach(animator, controller, 1f, controller != null ? OniLooks.For(controller.Archetype).HeadRanges : HeadTurn.Human);
            }
        }

        public void TriggerAttack()
        {
            if (animator != null)
            {
                animator.SetTrigger(AttackTriggerId);
            }
        }

        public void Apply(in CharacterPose pose, float deltaTime)
        {
            if (animator == null)
            {
                return;
            }

            // The oni's transform is its capsule's centre: as the capsule gets lower the model's feet stay on the floor.
            if (oni != null)
            {
                Vector3 place = transform.localPosition;
                transform.localPosition = new Vector3(place.x, -oni.CurrentHeight * 0.5f, place.z);
            }

            lastPoseMode = pose.Mode;

            bool isCrawling = (oni != null && (oni.PostureState.IsLow || oni.CurrentHeight <= 1.25f)) ||
                              pose.Posture == Posture.Crouch;
            // The crawl is for low ways: a low capsule while it holds someone is the drag's tell, its own whole-body clip.
            bool tell = oni != null && oni.IsGrabbing && oni.Hunched;
            animator.SetBool(IsCrawlingParamId, isCrawling && (oni == null || !oni.IsGrabbing));
            animator.SetBool(DragTellParamId, tell);
            // The kick at a cracked wall plays while the oni bashes one (rule state only); the push layer is off meanwhile.
            animator.SetBool(CrackBashParamId, oni != null && oni.BashingCrack != null && !oni.IsGrabbing && !oni.IsStunned);

            Vector3 local = oni != null ? oni.transform.InverseTransformDirection(oni.PlanarVelocity) : Vector3.zero;
            OniLocomotion.Weights mix = OniLocomotion.Mix(local.x, local.z, OniLocomotion.Stalker);
            HeavyOniCharacterView.SetWeights(animator, mix);
            LastMix = mix;
            animator.speed = 1f;
            animator.SetFloat(LocoRateId, OniLocomotion.PlaybackRate(local.x, local.z, OniLocomotion.Stalker));
            UpdatePushLayer(deltaTime);
            if (grabPose == null && animator != null)
            {
                grabPose = OniGrabPose.Attach(animator, oni);
            }

            grabPose?.Tick(deltaTime);
        }

        private OniGrabPose grabPose;

        private void UpdatePushLayer(float deltaTime)
        {
            if (animator.layerCount <= PushLayer)
            {
                return;
            }

            bool performing = oni != null && (oni.IsGrabbing || oni.IsStunned);
            bool base0 = animator.IsInTransition(0) || !animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion");
            bool wanted = oni != null && oni.IsPushingDoor && !performing && !base0;
            PushFade = Mathf.MoveTowards(PushFade, wanted ? 1f : 0f, deltaTime / (wanted ? PushFadeInSeconds : PushFadeOutSeconds));
            animator.SetLayerWeight(PushLayer, PushFade);
        }
    }
}
