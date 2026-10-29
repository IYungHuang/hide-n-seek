using System;

namespace HideNSeek.Core
{
    /// <summary>One kind of contact for the survival report: a damage tier (or spikes) and how often it repeats within one contact.</summary>
    public struct SurvivalScenario
    {
        public string Name;
        public DamageTier Tier;
        public float Momentum;

        /// <summary>For <see cref="DamageTier.Fixed"/> spike contacts: how many ticks one contact lasts.</summary>
        public int SpikeTicksPerContact;
    }

    /// <summary>
    /// How many hits a player lasts under the current damage numbers. A reference for the report only: it never feeds tuning
    /// (the same rule as the chase simulations).
    /// </summary>
    public static class SurvivalEstimate
    {
        /// <summary>Hits of this size needed to bring <paramref name="maxHp"/> to 0; <see cref="int.MaxValue"/> when the hit does nothing.</summary>
        public static int HitsToDeath(int maxHp, int damagePerHit)
        {
            if (damagePerHit <= 0)
            {
                return int.MaxValue;
            }

            return (maxHp + damagePerHit - 1) / damagePerHit;
        }

        /// <summary>Hits needed to reach critical health (a quarter of the maximum or less).</summary>
        public static int HitsToCritical(int maxHp, int damagePerHit)
        {
            if (damagePerHit <= 0)
            {
                return int.MaxValue;
            }

            int toLose = maxHp - maxHp / 4;
            return Math.Max(1, (toLose + damagePerHit - 1) / damagePerHit);
        }

        /// <summary>The damage of a tier from a motionless touch (min) up to <paramref name="momentum"/> (max). No randomness.</summary>
        public static (int min, int max) Damage(DamageTier tier, float momentum, DamageTuning tuning)
        {
            return (DamageRules.Amount(tier, 0f, tuning), DamageRules.Amount(tier, momentum, tuning));
        }
    }
}
