using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Visual presentation for the Stalker Oni (The Wasteland Biochemist).
    /// Drives the Locomotion BlendTree (Idle -> Creep Walk -> Sprint) and Attack states from <see cref="ICharacterView.Apply(in CharacterPose, float)"/>.
    /// </summary>
    public sealed class StalkerOniCharacterView : MonoBehaviour, ICharacterView
    {
        private static readonly int SpeedParamId = Animator.StringToHash("Speed");
        private static readonly int IsCrawlingParamId = Animator.StringToHash("IsCrawling");
        private static readonly int AttackTriggerId = Animator.StringToHash("Attack");

        [SerializeField] private Animator animator;
        private OniController oni;
        private PoseMode lastPoseMode = PoseMode.Patrol;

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
                OniHeadLook.Attach(animator, controller);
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

            lastPoseMode = pose.Mode;

            bool isCrawling = (oni != null && (oni.PostureState.IsLow || oni.CurrentHeight <= 1.25f)) ||
                              pose.Posture == Posture.Crouch;
            animator.SetBool(IsCrawlingParamId, isCrawling);

            float currentSpeed = (oni != null) ? oni.PlanarVelocity.magnitude : (pose.Speed01 * 4.5f);

            // Map physical velocity to Locomotion BlendTree:
            // 0.0 m/s = Idle (creepy breathing, twitching claws)
            // ~1.5 m/s = Creeping stalker walk (0.40)
            // >= 4.0 m/s = High-speed predatory sprint (1.0)
            float speedParam;
            if (currentSpeed < 0.08f)
            {
                speedParam = 0.0f;
            }
            else
            {
                speedParam = Mathf.Clamp(Mathf.Lerp(0.35f, 1.0f, (currentSpeed - 1.0f) / 3.0f), 0.30f, 1.0f);
            }
            animator.SetFloat(SpeedParamId, speedParam);

            if (currentSpeed > 0.08f)
            {
                // Synchronize animation cadence directly to physical velocity for grounded locomotion
                float targetRate = Mathf.Lerp(currentSpeed / 1.6f, currentSpeed / 3.2f, (speedParam - 0.35f) / 0.65f);
                animator.speed = Mathf.Clamp(targetRate, 0.7f, 2.2f);
            }
            else
            {
                animator.speed = 1.0f;
            }
        }
    }
}
