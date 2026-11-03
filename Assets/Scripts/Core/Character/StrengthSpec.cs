using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// How hard a body can hold, pull and grip, and how much friction its hands and soles have. Data from human-factors
    /// tables (plan 3b, reference data); the rules turn it into limits, they never invent a number of their own.
    /// </summary>
    [Serializable]
    public sealed class StrengthSpec
    {
        /// <summary>Newtons both hands can hold up in front of the chest (a carry). 245 N is 25 kg times g.</summary>
        public float HoldForce = 245f;

        /// <summary>Newtons both hands can pull back (a drag).</summary>
        public float PullForce = 400f;

        /// <summary>Newtons both hands can squeeze with before a grip slips.</summary>
        public float GripForce = 1000f;

        /// <summary>Static friction of a hand on a metal or wooden prop.</summary>
        public float HandFriction = 0.5f;

        /// <summary>Static friction of a boot sole on dry concrete.</summary>
        public float SoleFriction = 0.8f;

        /// <summary>An average adult: 245 / 400 / 1000 N, hands 0.5, soles 0.8.</summary>
        public static StrengthSpec Human => new StrengthSpec();

        /// <summary>Arm strengths (not friction) times <paramref name="ratio"/>.</summary>
        public StrengthSpec ScaledBy(float ratio)
        {
            return new StrengthSpec
            {
                HoldForce = HoldForce * ratio,
                PullForce = PullForce * ratio,
                GripForce = GripForce * ratio,
                HandFriction = HandFriction,
                SoleFriction = SoleFriction
            };
        }

        /// <summary>Muscle force goes with muscle cross-section, which grows with mass to the 2/3 power (a 70 kg person is the reference).</summary>
        public static StrengthSpec ForMass(float mass)
        {
            return Human.ScaledBy((float)Math.Pow(Math.Max(mass, 0f) / 70f, 2.0 / 3.0));
        }
    }
}
