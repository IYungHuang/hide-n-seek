using System;

namespace HideNSeek.Core
{
    public struct ImpulseResult
    {
        /// <summary>Newton-seconds along the normal; 0 when nothing was exchanged.</summary>
        public float Impulse;

        /// <summary>Velocity change for A (against the normal).</summary>
        public Planar DeltaA;

        /// <summary>Velocity change for B (along the normal).</summary>
        public Planar DeltaB;
    }

    /// <summary>
    /// Two bodies meeting on the floor plane exchange momentum: J = (1 + e) * closing speed / (1/mA + 1/mB). The one that
    /// charges in always loses speed; the lighter one takes more of the change. Pure and engine-free.
    /// </summary>
    public static class ContactImpulse
    {
        /// <summary>
        /// <paramref name="normal"/> points from A to B and need not be unit length. A zero-length normal, bodies that are
        /// separating, or two bodies that cannot move exchange nothing.
        /// </summary>
        public static ImpulseResult Resolve(Planar velocityA, IPhysicalProperties a, Planar velocityB, IPhysicalProperties b, Planar normal)
        {
            var none = new ImpulseResult();
            float length = normal.Length;
            if (length <= 1e-6f || float.IsNaN(length))
            {
                return none;
            }

            float nx = normal.X / length;
            float nz = normal.Z / length;
            float closing = (velocityA.X - velocityB.X) * nx + (velocityA.Z - velocityB.Z) * nz;
            if (!(closing > 0f))
            {
                return none;
            }

            float invA = PhysicalMath.InverseMass(a);
            float invB = PhysicalMath.InverseMass(b);
            float invSum = invA + invB;
            if (invSum <= 0f)
            {
                return none;
            }

            float j = (1f + PhysicalMath.CombinedRestitution(a, b)) * closing / invSum;
            return new ImpulseResult
            {
                Impulse = j,
                DeltaA = new Planar(-j * nx * invA, -j * nz * invA),
                DeltaB = new Planar(j * nx * invB, j * nz * invB)
            };
        }
    }
}
