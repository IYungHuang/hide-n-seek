using System;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Bodies that run into each other trade momentum before anyone grades the touch: the heavy one barely slows, the light
    /// one is thrown back (<see cref="ContactImpulse"/>). Runs ahead of <see cref="OniController"/>, so the oni's graze or
    /// grab is judged with the speeds after the impact. Knows nothing about what a body is: any <see cref="IPhysicalBody"/>
    /// registered in <see cref="PhysicalBodies"/> takes part.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class CharacterContacts : MonoBehaviour
    {
        /// <summary>Bodies this much apart (beyond touching) already count as in contact, so a fast pair is caught before they overlap.</summary>
        public const float ContactSlack = 0.05f;

        /// <summary>Raised for each exchange: the two bodies and the impulse in newton-seconds.</summary>
        public event Action<IPhysicalBody, IPhysicalBody, float> Contacted;

        private void Update()
        {
            if (GrayboxGame.Instance != null && !GrayboxGame.Instance.IsSimulationRunning)
            {
                return;
            }

            var bodies = PhysicalBodies.All;
            for (int i = 0; i < bodies.Count; i++)
            {
                IPhysicalBody a = bodies[i];
                if (a == null || !a.TakesContacts)
                {
                    continue;
                }

                for (int j = i + 1; j < bodies.Count; j++)
                {
                    IPhysicalBody b = bodies[j];
                    if (b == null || !b.TakesContacts)
                    {
                        continue;
                    }

                    Resolve(a, b);
                }
            }
        }

        private void Resolve(IPhysicalBody a, IPhysicalBody b)
        {
            Vector3 toB = b.Position - a.Position;
            toB.y = 0f;
            float reach = a.Radius + b.Radius + ContactSlack;
            if (toB.sqrMagnitude > reach * reach)
            {
                return;
            }

            Vector3 va = a.PlanarVelocity;
            Vector3 vb = b.PlanarVelocity;
            ImpulseResult result = ContactImpulse.Resolve(
                new Planar(va.x, va.z), a.Physical, new Planar(vb.x, vb.z), b.Physical, new Planar(toB.x, toB.z));
            if (result.Impulse <= 0f)
            {
                return;
            }

            Vector3 normal = toB.normalized;
            a.TakeImpulse(-normal * result.Impulse, b);
            b.TakeImpulse(normal * result.Impulse, a);
            Contacted?.Invoke(a, b, result.Impulse);
        }
    }
}
