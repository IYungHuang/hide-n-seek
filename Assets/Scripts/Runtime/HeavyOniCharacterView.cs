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

        public void TriggerRoar()
        {
            if (animator != null)
            {
                animator.SetTrigger(RoarTriggerId);
            }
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
            if (currentSpeed < 0.08f)
            {
                speedParam = 0.0f;
            }
            else
            {
                // Smooth ramp from Walk (0.45) at 1.5 m/s to Run (1.0) at 4.2 m/s
                speedParam = Mathf.Clamp(Mathf.Lerp(0.40f, 1.0f, (currentSpeed - 1.2f) / 3.0f), 0.35f, 1.0f);
            }
            animator.SetFloat(SpeedParamId, speedParam);

            if (currentSpeed > 0.08f)
            {
                // Synchronize animation cadence directly to physical velocity so feet stay anchored
                float targetRate = Mathf.Lerp(currentSpeed / 1.8f, currentSpeed / 3.6f, (speedParam - 0.4f) / 0.6f);
                animator.speed = Mathf.Clamp(targetRate, 0.7f, 2.0f);
            }
            else
            {
                // Stationary: play heavy breathing idle at natural 1.0x tempo
                animator.speed = 1.0f;
            }
        }
    }
}
