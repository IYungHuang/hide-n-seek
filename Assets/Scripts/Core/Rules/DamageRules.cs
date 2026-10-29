using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// How hard a contact is. The tier is the outcome of the contact; physics (attacker mass x closing speed) only
    /// picks the value inside the tier's range. <see cref="Fixed"/> means the caller supplies the amount (spikes, tests).
    /// </summary>
    public enum DamageTier
    {
        Fixed,
        Graze,
        Hit,
        Tackle,
        Slam
    }

    public sealed class DamageTuning
    {
        public int GrazeMin = 3;
        public int GrazeMax = 8;
        public int HitMin = 20;
        public int HitMax = 30;
        public int TackleMin = 35;
        public int TackleMax = 45;
        public int SlamMin = 45;
        public int SlamMax = 65;

        /// <summary>Momentum (kg*m/s) that reaches the top of a tier: standard oni 150 kg x chase 4.59 m/s.</summary>
        public float ReferenceMomentum = 690f;
    }

    /// <summary>
    /// The one shape every damage source sends to a player. <see cref="CanKnockDown"/> is data for the grab rules;
    /// sources that must never knock down (drones, spikes) send false.
    /// </summary>
    public struct DamageEvent
    {
        public DamageTier Tier;
        public int Amount;
        public float Momentum;
        public string Source;
        public bool CanKnockDown;

        public static DamageEvent Fixed(int amount, string source)
        {
            return new DamageEvent
            {
                Tier = DamageTier.Fixed,
                Amount = amount,
                Momentum = 0f,
                Source = source,
                CanKnockDown = false
            };
        }

        public static DamageEvent FromContact(DamageTier tier, float momentum, string source, DamageTuning tuning)
        {
            return new DamageEvent
            {
                Tier = tier,
                Amount = DamageRules.Amount(tier, momentum, tuning),
                Momentum = momentum,
                Source = source,
                CanKnockDown = tier == DamageTier.Tackle || tier == DamageTier.Slam
            };
        }
    }

    public static class DamageRules
    {
        public static int Amount(DamageTier tier, float momentum, DamageTuning tuning)
        {
            int min;
            int max;
            switch (tier)
            {
                case DamageTier.Graze:
                    min = tuning.GrazeMin;
                    max = tuning.GrazeMax;
                    break;
                case DamageTier.Hit:
                    min = tuning.HitMin;
                    max = tuning.HitMax;
                    break;
                case DamageTier.Tackle:
                    min = tuning.TackleMin;
                    max = tuning.TackleMax;
                    break;
                case DamageTier.Slam:
                    min = tuning.SlamMin;
                    max = tuning.SlamMax;
                    break;
                default:
                    return 0;
            }

            float t = tuning.ReferenceMomentum > 0f ? momentum / tuning.ReferenceMomentum : 0f;
            if (float.IsNaN(t) || t < 0f)
            {
                t = 0f;
            }
            else if (t > 1f)
            {
                t = 1f;
            }

            return (int)Math.Round(min + (max - min) * t, MidpointRounding.AwayFromZero);
        }

        /// <summary>Attacker mass times the part of the closing speed that points at the target; moving apart is 0.</summary>
        public static float ClosingMomentum(float attackerMass, Planar attackerVelocity, Planar targetVelocity, Planar attackerToTarget)
        {
            float length = attackerToTarget.Length;
            if (length <= 1e-6f)
            {
                return 0f;
            }

            float relX = attackerVelocity.X - targetVelocity.X;
            float relZ = attackerVelocity.Z - targetVelocity.Z;
            float closing = (relX * attackerToTarget.X + relZ * attackerToTarget.Z) / length;
            return attackerMass * Math.Max(0f, closing);
        }
    }
}
