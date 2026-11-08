using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Visual presentation for the Heavy Armored Oni (Rustbound Juggernaut).
    /// Drives the Locomotion state (a direct blend whose weights come from <see cref="OniLocomotion.Mix"/>: the angle of the body's
    /// travel against its facing gives the forward and the side-step share, its speed the amplitude), Attack and
    /// Roar states from <see cref="ICharacterView.Apply(in CharacterPose, float)"/>. The legs play what the body does: the body's
    /// real velocity in its own frame, in m/s divided by the model's scale.
    /// </summary>
    public sealed class HeavyOniCharacterView : MonoBehaviour, ICharacterView
    {
        private static readonly int IdleId = Animator.StringToHash(OniLocomotion.WeightIdle);
        private static readonly int WalkId = Animator.StringToHash(OniLocomotion.WeightWalk);
        private static readonly int RunId = Animator.StringToHash(OniLocomotion.WeightRun);
        private static readonly int SideRightId = Animator.StringToHash(OniLocomotion.WeightSideRight);
        private static readonly int SideLeftId = Animator.StringToHash(OniLocomotion.WeightSideLeft);
        private static readonly int WalkBackId = Animator.StringToHash(OniLocomotion.WeightWalkBack);
        private static readonly int RunBackId = Animator.StringToHash(OniLocomotion.WeightRunBack);
        private static readonly int AttackTriggerId = Animator.StringToHash("Attack");
        private static readonly int RoarTriggerId = Animator.StringToHash("Roar");
        private static readonly int RoarUpperTriggerId = Animator.StringToHash("RoarUpper");
        private static readonly int CrackBashParamId = Animator.StringToHash("CrackBash");
        private static readonly int LocoRateId = Animator.StringToHash("LocoRate");
        private static readonly int RoarStateId = Animator.StringToHash("Roar");

        /// <summary>Planar speed (m/s) below which the oni counts as standing: the line between the whole-body and the upper-body roar (the locomotion blend has no cut: it reads the velocity itself).</summary>
        public const float StandingSpeed = 0.08f;

        /// <summary>The helmet and mask follow this share of the head bone's turn, the rest the chest's (<c>HELMET_HEAD_SHARE</c> in <c>tools/rig_meshy_oni.py</c>; change both together). The head look aims the helmet with it.</summary>
        public const float HelmetHeadShare = 0.4f;

        /// <summary>Seconds to fade the upper-body layer in or out.</summary>
        private const float UpperFadeSeconds = 0.15f;

        /// <summary>Seconds the push layer takes to go out: the roar layer's exit transition (<c>CharacterPipeline.BuildUpperBodyRoar</c>, 0.20 s). It comes in over <see cref="UpperFadeSeconds"/>.</summary>
        private const float PushFadeOutSeconds = 0.20f;

        /// <summary>Index of the door push layer (<c>CharacterPipeline.BuildUpperBodyPush</c>), above the roar's; absent on an older controller.</summary>
        public const int PushLayer = 2;

        /// <summary>Index of the upper-body layer (<c>CharacterPipeline.BuildUpperBodyRoar</c>); absent on an older controller.</summary>
        private const int UpperLayer = 1;

        [SerializeField] private Animator animator;
        private OniController oni;
        private PoseMode lastPoseMode = PoseMode.Patrol;
        private float lastRoarTime = -999f;
        private float modelScale = 1f;

        /// <summary>The weights set on the last frame and the body velocity (right, forward, scale-1 m/s) they came from; for tests and diagnostics.</summary>
        public OniLocomotion.Weights LastMix { get; private set; }
        public Vector2 LastLocal { get; private set; }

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
                OniHeadLook.Attach(animator, controller, HelmetHeadShare,
                    controller != null ? OniLooks.For(controller.Archetype).HeadRanges : OniLooks.HeavyHeadRanges);
            }

            if (controller != null)
            {
                OniLook look = OniLooks.For(controller.Archetype);
                modelScale = look.Scale;
                Color tintColor = look.Tint;
                if (!Mathf.Approximately(look.Scale, 1f))
                {
                    transform.localScale = Vector3.one * look.Scale;
                }

                if (tintColor != Color.white)
                {
                    Renderer[] renderers = GetComponentsInChildren<Renderer>();
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        if (renderers[i] != null)
                        {
                            Material mat = renderers[i].material;
                            if (mat != null)
                            {
                                mat.color = mat.color * tintColor;
                            }
                        }
                    }
                }
            }
        }

        public void TriggerAttack()
        {
            if (animator != null)
            {
                animator.SetTrigger(AttackTriggerId);
            }
        }

        /// <summary>
        /// The roar is authored standing on planted feet: a standing oni plays it whole, a moving one only on its upper body
        /// (spine, head, arms) while the legs keep walking, so the feet never slide under a roaring stance.
        /// </summary>
        public void TriggerRoar()
        {
            if (animator == null)
            {
                return;
            }

            if (HasUpperLayer && Speed > StandingSpeed)
            {
                animator.SetTrigger(RoarUpperTriggerId);
            }
            else
            {
                animator.SetTrigger(RoarTriggerId);
            }
        }

        private bool HasUpperLayer => animator.layerCount > UpperLayer;

        private bool HasPushLayer => animator.layerCount > PushLayer;

        /// <summary>Test hook: the oni shows the push pose whatever its hands do (to measure the pose on the model).</summary>
        public bool ForcePush { get; set; }

        /// <summary>The push layer's own fade (0 to 1), before the roar takes its share; what the layer's weight is without a roar.</summary>
        public float PushFade { get; private set; }

        /// <summary>
        /// The relaxed hands-forward push pose is on the upper body while the oni pushes a door (<see cref="OniController.IsPushingDoor"/>,
        /// rule state, never a bone) and a whole-body performance (attack, roar, grab, stun) is not playing; it fades in over
        /// <see cref="UpperFadeSeconds"/> and out over <see cref="PushFadeOutSeconds"/> (the roar layer's own fade times). The roar on the upper layer
        /// wins: the push layer's weight is its fade times what the roar leaves of 1, so at a full roar it is out.
        /// </summary>
        private OniGrabPose grabPose;

        private void UpdatePushLayer(float deltaTime)
        {
            if (!HasPushLayer)
            {
                return;
            }

            bool performing = oni != null && (oni.IsGrabbing || oni.IsStunned);
            bool base0 = animator.IsInTransition(0) || !animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion");
            bool wanted = ForcePush || (oni != null && oni.IsPushingDoor && !performing && !base0);
            float seconds = wanted ? UpperFadeSeconds : PushFadeOutSeconds;
            PushFade = Mathf.MoveTowards(PushFade, wanted ? 1f : 0f, deltaTime / seconds);
            float roar = HasUpperLayer ? animator.GetLayerWeight(UpperLayer) : 0f;
            animator.SetLayerWeight(PushLayer, PushFade * (1f - roar));
        }

        private float Speed => oni != null ? oni.PlanarVelocity.magnitude : 0f;

        /// <summary>
        /// A whole-body roar that is still playing when the oni starts to move (its stun ends) hands over to the upper body
        /// at the same moment of the clip, and the legs go back to the stride. The upper layer is only weighted while it roars.
        /// </summary>
        private void KeepRoarOffMovingFeet(float speed, float deltaTime)
        {
            if (!HasUpperLayer)
            {
                return;
            }

            AnimatorStateInfo whole = animator.GetCurrentAnimatorStateInfo(0);
            if (whole.shortNameHash == RoarStateId && speed > StandingSpeed && !animator.IsInTransition(0))
            {
                animator.Play(RoarStateId, UpperLayer, whole.normalizedTime);
                animator.CrossFadeInFixedTime("Locomotion", 0.2f, 0);
            }

            AnimatorStateInfo upper = animator.GetCurrentAnimatorStateInfo(UpperLayer);
            bool roaring = upper.shortNameHash == RoarStateId || animator.GetNextAnimatorStateInfo(UpperLayer).shortNameHash == RoarStateId;
            float weight = Mathf.MoveTowards(animator.GetLayerWeight(UpperLayer), roaring ? 1f : 0f, deltaTime / UpperFadeSeconds);
            animator.SetLayerWeight(UpperLayer, weight);
        }

        /// <summary>
        /// The one speed multiplier of the locomotion state (<see cref="OniLocomotion.PlaybackRate"/>): 1 while a roar or an attack
        /// is on or fading, so they keep their tempo.
        /// </summary>
        private float LocomotionRate(float right, float forward)
        {
            if (animator.IsInTransition(0) || !animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"))
            {
                return 1f;
            }

            return OniLocomotion.PlaybackRate(right, forward);
        }

        /// <summary>Puts the clips' weights on the animator's direct blend (also used to pose a model by hand).</summary>
        public static void SetWeights(Animator target, OniLocomotion.Weights mix)
        {
            target.SetFloat(IdleId, mix.Idle);
            target.SetFloat(WalkId, mix.Walk);
            target.SetFloat(RunId, mix.Run);
            target.SetFloat(SideRightId, mix.SideRight);
            target.SetFloat(SideLeftId, mix.SideLeft);
            target.SetFloat(WalkBackId, mix.WalkBack);
            target.SetFloat(RunBackId, mix.RunBack);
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

            // The body's real velocity in its own frame (right, forward), in the units of a scale-1 model: the clips' feet move at
            // their measured ground speeds (OniLocomotion), a model scaled by s moves its feet s times as fast.
            Vector3 local = oni != null ? oni.transform.InverseTransformDirection(oni.PlanarVelocity) / modelScale : Vector3.zero;
            OniLocomotion.Weights mix = OniLocomotion.Mix(local.x, local.z);
            SetWeights(animator, mix);
            LastMix = mix;
            LastLocal = new Vector2(local.x, local.z);

            // Inside the clips' speeds the carried speed is the stride (rate 1); past a gait's natural speed the same clips play
            // faster by the ratio of the body's speed to what the mix carries, which keeps the feet on the floor. On the locomotion
            // state only (its speed multiplier), so the roar and the attack keep their tempo.
            animator.speed = 1f;
            animator.SetFloat(LocoRateId, LocomotionRate(local.x, local.z));
            float currentSpeed = oni != null ? oni.PlanarVelocity.magnitude : 0f;
            KeepRoarOffMovingFeet(currentSpeed, deltaTime);
            // The punch on a cracked wall plays while the oni bashes one (rule state, never a bone); the door push layer is off meanwhile
            // (its base state is not Locomotion) and the head look stands aside for it as for any authored performance.
            animator.SetBool(CrackBashParamId, oni != null && oni.BashingCrack != null && !oni.IsGrabbing && !oni.IsStunned);
            UpdatePushLayer(deltaTime);
            if (grabPose == null && animator != null)
            {
                grabPose = OniGrabPose.Attach(animator, oni);
            }

            grabPose?.Tick(deltaTime);
        }
    }
}
