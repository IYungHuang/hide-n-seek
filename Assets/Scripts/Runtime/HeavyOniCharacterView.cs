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

        public void Apply(in CharacterPose pose, float deltaTime)
        {
            if (animator == null)
            {
                return;
            }

            // Normalised speed against top chase speed
            if (pose.Speed01 > 0.05f)
            {
                animator.speed = Mathf.Clamp(pose.Speed01 * 1.3f, 0.4f, 1.8f);
            }
            else
            {
                // Slow subtle breathing movement while stationary
                animator.speed = 0.15f;
            }
        }
    }
}
