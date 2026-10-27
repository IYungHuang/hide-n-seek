using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Visual presentation for the Heavy Armored Oni (Rustbound Juggernaut).
    /// Drives the Animator component from <see cref="ICharacterView.Apply(in CharacterPose, float)"/>.
    /// </summary>
    public sealed class HeavyOniCharacterView : MonoBehaviour, ICharacterView
    {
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

        /// <summary>Estimated distance in meters covered per full animation cycle at 1.0x playback speed.</summary>
        public float StrideDistancePerCycle = 1.35f;

        public void Apply(in CharacterPose pose, float deltaTime)
        {
            if (animator == null)
            {
                return;
            }

            float speed = (oni != null) ? oni.PlanarVelocity.magnitude : (pose.Speed01 * 4.5f);

            if (speed > 0.10f)
            {
                // Synchronize animation cadence directly to physical velocity so feet stay grounded without skating
                float targetRate = speed / StrideDistancePerCycle;
                animator.speed = Mathf.Clamp(targetRate, 0.5f, 2.2f);
            }
            else
            {
                // Stationary: subtle slow idle breathing
                animator.speed = 0.15f;
            }
        }
    }
}
