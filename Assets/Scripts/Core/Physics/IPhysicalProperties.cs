using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// What the contact rules need to know about anything that can be hit: how heavy it is, how bouncy, and whether it
    /// is bolted down. Characters, props and doors all answer the same three questions.
    /// </summary>
    public interface IPhysicalProperties
    {
        /// <summary>Kilograms.</summary>
        float Mass { get; }

        /// <summary>0 = a dead stop on contact, 1 = a perfect bounce. People are soft: about 0.2.</summary>
        float Restitution { get; }

        /// <summary>Bolted to the floor: takes the whole reflected impulse and never moves.</summary>
        bool Anchored { get; }
    }

    public static class PhysicalMath
    {
        /// <summary>1 / mass; 0 for anchored or massless bodies, which do not change speed.</summary>
        public static float InverseMass(IPhysicalProperties p)
        {
            if (p == null || p.Anchored || p.Mass <= 0f)
            {
                return 0f;
            }

            return 1f / p.Mass;
        }

        /// <summary>The smaller of the two: the softer body decides how much bounce a contact has.</summary>
        public static float CombinedRestitution(IPhysicalProperties a, IPhysicalProperties b)
        {
            return Math.Min(a.Restitution, b.Restitution);
        }
    }
}
