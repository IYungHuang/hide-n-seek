using System;

namespace HideNSeek.Core
{
    /// <summary>One swinging leaf as the contact rules see it: how heavy, how long (hinge to free edge), how bouncy.</summary>
    public sealed class DoorLeafSpec : IPhysicalProperties
    {
        /// <summary>Kilograms. A steel door leaf is about 40 to 60.</summary>
        public float Mass { get; set; } = 50f;

        /// <summary>Metres from the hinge to the free edge.</summary>
        public float Width { get; set; }

        public float Restitution { get; set; } = 0.3f;

        public bool Anchored => false;
    }

    public struct DoorKick
    {
        /// <summary>Newton-seconds the body gives up to the leaves (never negative).</summary>
        public float Impulse;

        /// <summary>How fast the door swings open right after the kick, degrees per second.</summary>
        public float OpenDegreesPerSecond;
    }

    /// <summary>
    /// A swing door is two hinged leaves, not a fixed kick. A body that meets them pushes at some distance r from the
    /// hinge, where a leaf of inertia I about its hinge behaves like a mass I / r^2 at that point. The same force that
    /// swings the leaves pushes back on the body (F = m a both ways), so a faster body opens the door faster and louder
    /// and gives up more speed.
    /// </summary>
    public static class DoorLeaf
    {
        private const float MinArm = 0.2f;

        /// <summary>About the hinge: m w^2 / 3.</summary>
        public static float Inertia(DoorLeafSpec leaf) => leaf.Mass * leaf.Width * leaf.Width / 3f;

        /// <summary>The mass a push at distance <paramref name="r"/> from the hinge feels (r kept within 0.2 m and the leaf's width).</summary>
        public static float EffectiveMass(DoorLeafSpec leaf, float r)
        {
            float arm = Math.Max(MinArm, Math.Min(leaf.Width, r));
            return Inertia(leaf) / (arm * arm);
        }

        /// <summary>
        /// Kick when a body meets the leaves. A shoulder push stays on the leaf, so the contact is perfectly inelastic
        /// (restitution 0, not the leaf's 0.3): J = v / (1/m + 1/Meff) with Meff the touched leaves' effective masses
        /// added, and the leaves' edge then moves with the body: opening speed = (v - J/m) / r in degrees per second.
        /// </summary>
        public static DoorKick Kick(IPhysicalProperties body, float approachSpeed, DoorLeafSpec leaf, float r1, float r2, bool touches1, bool touches2)
        {
            var none = new DoorKick();
            float invBody = PhysicalMath.InverseMass(body);
            if (!(approachSpeed > 0f) || float.IsInfinity(approachSpeed) || invBody <= 0f || (!touches1 && !touches2))
            {
                return none;
            }

            float meff = 0f;
            float arm = 0f;
            int touched = 0;
            if (touches1)
            {
                meff += EffectiveMass(leaf, r1);
                arm += Math.Max(MinArm, Math.Min(leaf.Width, r1));
                touched++;
            }

            if (touches2)
            {
                meff += EffectiveMass(leaf, r2);
                arm += Math.Max(MinArm, Math.Min(leaf.Width, r2));
                touched++;
            }

            arm /= touched;
            float impulse = approachSpeed / (invBody + 1f / meff);
            float after = approachSpeed - impulse * invBody;
            return new DoorKick
            {
                Impulse = impulse,
                OpenDegreesPerSecond = Math.Max(0f, after) / arm * (180f / (float)Math.PI)
            };
        }

        /// <summary>The kick's opening speed after <paramref name="seconds"/>: the door coasts on, slowed by the hinge.</summary>
        public static float DecayedOpenSpeed(float openDegreesPerSecond, float hingeDamping, float seconds)
        {
            return openDegreesPerSecond * (float)Math.Exp(-hingeDamping * Math.Max(0f, seconds));
        }
    }
}
