namespace HideNSeek.Core
{
    /// <summary>
    /// What a breaching charge does to what stands near it (D-082). Rules only; the numbers are starting values the user can change after
    /// playing, and the shape is a stated model, not a measurement: the push a body takes is an impulse that falls off in a straight line from
    /// <see cref="PeakImpulse"/> at the charge to nothing at the blast radius (the same impulse for any body, so the lighter it is the faster it
    /// is thrown, as a pressure wave pushes by the area it meets), and the harm is the damage tier of the band the body stands in
    /// (<see cref="TierAt"/>), valued inside the tier by that impulse as momentum (<see cref="DamageEvent.FromContact"/>).
    /// </summary>
    public static class BlastRules
    {
        /// <summary>The impulse (N s) at the charge: a 70 kg survivor right beside it is given 5.7 m/s.</summary>
        public const float PeakImpulse = 400f;

        /// <summary>Damage is valued inside its tier by the impulse as momentum, the top of a tier being the impulse at the charge itself.</summary>
        private static readonly DamageTuning Tuning = new DamageTuning { ReferenceMomentum = PeakImpulse };

        /// <summary>The impulse (N s) a body <paramref name="distance"/> from the charge is given, within <paramref name="radius"/> of it; 0 beyond.</summary>
        public static float Impulse(float distance, float radius)
        {
            if (radius <= 0f || distance >= radius)
            {
                return 0f;
            }

            float d = distance < 0f ? 0f : distance;
            return PeakImpulse * (1f - d / radius);
        }

        /// <summary>
        /// The damage tier for a body <paramref name="distance"/> from the charge: the inner third of the radius is a slam, the middle third a
        /// tackle (both knock a player down), the outer third a hit; <see cref="DamageTier.Fixed"/> (none) beyond the radius.
        /// </summary>
        public static DamageTier TierAt(float distance, float radius)
        {
            if (radius <= 0f || distance >= radius)
            {
                return DamageTier.Fixed;
            }

            float share = (distance < 0f ? 0f : distance) / radius;
            return share < 1f / 3f ? DamageTier.Slam : share < 2f / 3f ? DamageTier.Tackle : DamageTier.Hit;
        }

        /// <summary>The blow a player <paramref name="distance"/> from the charge takes: its tier and the damage inside it.</summary>
        public static DamageEvent Blow(float distance, float radius, string source)
        {
            DamageTier tier = TierAt(distance, radius);
            return DamageEvent.FromContact(tier, Impulse(distance, radius), source, Tuning);
        }
    }
}
