using System;

namespace HideNSeek.Core
{
    public enum TipOutcome { Stays, Slides, Topples }

    /// <summary>
    /// Whether a hit tips a standing prop over, slides it, or leaves it rocking (spec 5.3). One rule for every prop; the
    /// inputs are all data: the <see cref="PhysicalPropSpec"/> (mass, footprint, height, centre of mass, friction, optional
    /// pivot inertia), the body that hits (mass, restitution), its closing speed, the direction of the hit in the prop's
    /// own frame (x across, z along) and the height of the contact above the floor.
    /// <para>
    /// The prop turns about the footprint edge on the far side of the hit. b is the horizontal distance from the centre
    /// of mass to that edge along the hit, |dx| HalfX + |dz| HalfZ for a unit direction (dx, dz); c is the centre-of-mass
    /// height. The impulse J = (1 + e) v / (1/m_body + h^2 / I_edge) gives the prop a rotation w = J h / I_edge; it tips
    /// when 1/2 I_edge w^2 &gt; m g (sqrt(b^2 + c^2) - c), the energy to lift the centre of mass over the edge.
    /// </para>
    /// These formulas derive and check starting values; the rigidbody still decides what really happens.
    /// </summary>
    public static class TipRules
    {
        public const float Gravity = 9.81f;

        /// <summary>A shove that carries the prop further than this (m) along the floor counts as a slide, not a rock.</summary>
        public const float MinSlideDistance = 0.1f;

        public static bool Topples(PhysicalPropSpec prop, IPhysicalProperties body, float closingSpeed, float contactHeight, Planar direction)
        {
            return Predict(prop, body, closingSpeed, contactHeight, direction) == TipOutcome.Topples;
        }

        public static TipOutcome Predict(PhysicalPropSpec prop, IPhysicalProperties body, float closingSpeed, float contactHeight, Planar direction)
        {
            if (prop == null || body == null || prop.Anchored || !(closingSpeed > 0f) || !(contactHeight > 0f)
                || !TryUnit(direction, out float dx, out float dz))
            {
                return TipOutcome.Stays;
            }

            float b = SupportDistance(prop, dx, dz);
            float inertia = PivotInertia(prop, dx, dz);
            float effectiveMass = inertia / (contactHeight * contactHeight);
            float invSum = PhysicalMath.InverseMass(body) + 1f / effectiveMass;
            float impulse = (1f + PhysicalMath.CombinedRestitution(prop, body)) * closingSpeed / invSum;
            float omega = impulse * contactHeight / inertia;
            if (0.5f * inertia * omega * omega > LiftEnergy(prop, b))
            {
                return TipOutcome.Topples;
            }

            float slideSpeed = impulse / prop.Mass;
            float slideDistance = slideSpeed * slideSpeed / (2f * Math.Max(prop.Friction, 1e-3f) * Gravity);
            return slideDistance > MinSlideDistance ? TipOutcome.Slides : TipOutcome.Stays;
        }

        /// <summary>Steady push: true when force * height beats the restoring torque m g b.</summary>
        public static bool SteadyPushTopples(PhysicalPropSpec prop, float force, float height, Planar direction)
        {
            if (prop == null || prop.Anchored || !TryUnit(direction, out float dx, out float dz))
            {
                return false;
            }

            return force * height > prop.Mass * Gravity * SupportDistance(prop, dx, dz);
        }

        /// <summary>True when the push beats static friction, mu m g.</summary>
        public static bool SteadyPushSlides(PhysicalPropSpec prop, float force)
        {
            return prop != null && !prop.Anchored && force > prop.Friction * prop.Mass * Gravity;
        }

        /// <summary>Horizontal distance from the centre of mass to the far footprint edge along the unit direction (dx, dz).</summary>
        public static float SupportDistance(PhysicalPropSpec prop, float dx, float dz)
        {
            return Math.Abs(dx) * prop.HalfX + Math.Abs(dz) * prop.HalfZ;
        }

        /// <summary>The spec's own <see cref="PhysicalPropSpec.PivotInertia"/>, or a uniform box about the far bottom edge.</summary>
        public static float PivotInertia(PhysicalPropSpec prop, float dx, float dz)
        {
            if (prop.PivotInertia > 0f)
            {
                return prop.PivotInertia;
            }

            float b = SupportDistance(prop, dx, dz);
            float h = prop.Height;
            // Spread of the footprint along the hit: a rectangle turned against the direction is wider than its side.
            float along = (dx * dx * 4f * prop.HalfX * prop.HalfX + dz * dz * 4f * prop.HalfZ * prop.HalfZ) / 12f;
            return prop.Mass * (along + h * h / 12f + b * b + h * h / 4f);
        }

        private static float LiftEnergy(PhysicalPropSpec prop, float b)
        {
            float c = prop.CenterOfMassHeight;
            return prop.Mass * Gravity * ((float)Math.Sqrt(b * b + c * c) - c);
        }

        private static bool TryUnit(Planar direction, out float dx, out float dz)
        {
            float length = direction.Length;
            if (!(length > 1e-6f))
            {
                dx = 0f;
                dz = 0f;
                return false;
            }

            dx = direction.X / length;
            dz = direction.Z / length;
            return true;
        }
    }
}
