using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Visual presentation for the Heavy Armored Oni (Rustbound Juggernaut).
    /// Drives the 1D BlendTree Locomotion (Walk -> Sprint) from <see cref="ICharacterView.Apply(in CharacterPose, float)"/>.
    /// </summary>
    public sealed class HeavyOniCharacterView : MonoBehaviour, ICharacterView
    {
        private static readonly int SpeedParamId = Animator.StringToHash("Speed");

        [SerializeField] private Animator animator;
        private OniController oni;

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
        }

        public void Apply(in CharacterPose pose, float deltaTime)
        {
            if (animator == null)
            {
                return;
            }

            float currentSpeed = (oni != null) ? oni.PlanarVelocity.magnitude : (pose.Speed01 * 4.5f);
            float speed01 = Mathf.Clamp01(pose.Speed01);

            // Pass normalized speed to BlendTree: 0.0 = Mutant Walk, 1.0 = Heavy Sprint
            animator.SetFloat(SpeedParamId, speed01);

            if (currentSpeed > 0.10f)
            {
                // Synchronize animation cadence directly to physical velocity so feet stay grounded without skating
                // At patrol walk (~2.0 m/s), rate is ~1.0x. At chase sprint (~4.5 m/s), rate is ~1.15x.
                float targetRate = Mathf.Lerp(currentSpeed / 1.9f, currentSpeed / 3.8f, speed01);
                animator.speed = Mathf.Clamp(targetRate, 0.6f, 2.2f);
            }
            else
            {
                // Stationary: subtle slow idle breathing
                animator.speed = 0.15f;
            }
        }
    }
}
