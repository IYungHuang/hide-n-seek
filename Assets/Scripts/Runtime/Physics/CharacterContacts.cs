using System;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Where character contacts are announced. The physics engine solves every contact (characters, props, walls are all
    /// colliders with a mass and a restitution, D-061); a character's collision callback reports the pair here, so the HUD,
    /// the audio and the tests can listen. It resolves nothing itself.
    /// </summary>
    public sealed class CharacterContacts : MonoBehaviour
    {
        /// <summary>A prop already sliding toward a body at this speed (m/s) is the prop's collision to take the impact from.</summary>
        public const float PropApproachSpeed = 0.05f;

        /// <summary>Raised for each pair of characters that meet: the two bodies and the impulse the engine applied (newton-seconds).</summary>
        public event Action<IPhysicalBody, IPhysicalBody, float> Contacted;

        /// <summary>Raised when a body and a prop meet: the body, the prop, the impulse in newton-seconds and the point of contact.</summary>
        public event Action<IPhysicalBody, IPhysicalProp, float, Vector3> PropContacted;

        private static CharacterContacts current;

        private void OnEnable() => current = this;

        private void OnDisable()
        {
            if (current == this)
            {
                current = null;
            }
        }

        /// <summary>Both characters see the same collision; only the one with the lower instance id reports it, so a pair counts once.</summary>
        public static void Report(IPhysicalBody a, IPhysicalBody b, float impulse)
        {
            if (current == null || current.Contacted == null)
            {
                return;
            }

            if (a is Component ca && b is Component cb && ca.GetInstanceID() > cb.GetInstanceID())
            {
                return;
            }

            current.Contacted(a, b, impulse);
        }

        public static void ReportProp(IPhysicalBody body, IPhysicalProp prop, float impulse, Vector3 point)
        {
            current?.PropContacted?.Invoke(body, prop, impulse, point);
        }
    }
}
