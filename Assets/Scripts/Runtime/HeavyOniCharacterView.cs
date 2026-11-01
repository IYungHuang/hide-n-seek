using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Visual presentation for the Heavy Armored Oni (Rustbound Juggernaut).
    /// Drives the 3-state Locomotion BlendTree (Idle -> Walk -> Sprint), Attack, and Roar states from <see cref="ICharacterView.Apply(in CharacterPose, float)"/>.
    /// </summary>
    public sealed class HeavyOniCharacterView : MonoBehaviour, ICharacterView
    {
        private static readonly int SpeedParamId = Animator.StringToHash("Speed");
        private static readonly int AttackTriggerId = Animator.StringToHash("Attack");
        private static readonly int RoarTriggerId = Animator.StringToHash("Roar");
        private static readonly int RoarUpperTriggerId = Animator.StringToHash("RoarUpper");
        private static readonly int LocoRateId = Animator.StringToHash("LocoRate");
        private static readonly int RoarStateId = Animator.StringToHash("Roar");

        /// <summary>Planar speed (m/s) below which the oni counts as standing: the locomotion's idle cut and the line between the whole-body and the upper-body roar.</summary>
        public const float StandingSpeed = 0.08f;

        /// <summary>Seconds to fade the upper-body layer in or out.</summary>
        private const float UpperFadeSeconds = 0.15f;

        /// <summary>Index of the upper-body layer (<c>CharacterPipeline.BuildUpperBodyRoar</c>); absent on an older controller.</summary>
        private const int UpperLayer = 1;

        [SerializeField] private Animator animator;
        private OniController oni;
        private PoseMode lastPoseMode = PoseMode.Patrol;
        private float lastRoarTime = -999f;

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
            }

            if (controller != null)
            {
                OniLook look = OniLooks.For(controller.Archetype);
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

        public void Apply(in CharacterPose pose, float deltaTime)
        {
            if (animator == null)
            {
                return;
            }

            lastPoseMode = pose.Mode;

            float currentSpeed = (oni != null) ? oni.PlanarVelocity.magnitude : (pose.Speed01 * 4.5f);

            // Map physical speed to BlendTree:
            // 0.0 m/s = 0.0 (Breathing Idle)
            // ~2.0 m/s = 0.45 (Mutant Walk)
            // >= 4.0 m/s = 1.0 (Mutant Sprint)
            float speedParam;
            if (currentSpeed < StandingSpeed)
            {
                speedParam = 0.0f;
            }
            else
            {
                // Smooth ramp from Walk (0.45) at 1.5 m/s to Run (1.0) at 4.2 m/s
                speedParam = Mathf.Clamp(Mathf.Lerp(0.40f, 1.0f, (currentSpeed - 1.2f) / 3.0f), 0.35f, 1.0f);
            }
            animator.SetFloat(SpeedParamId, speedParam);

            // Stride cadence follows the body's speed (feet stay anchored) through the locomotion state's own multiplier, so the
            // roar and the attack keep their tempo; standing, the breathing idle plays at 1x.
            float rate = 1f;
            if (currentSpeed > StandingSpeed)
            {
                float targetRate = Mathf.Lerp(currentSpeed / 1.8f, currentSpeed / 3.6f, (speedParam - 0.4f) / 0.6f);
                rate = Mathf.Clamp(targetRate, 0.7f, 2.0f);
            }

            animator.speed = 1f;
            animator.SetFloat(LocoRateId, rate);
            KeepRoarOffMovingFeet(currentSpeed, deltaTime);
        }
    }
}
