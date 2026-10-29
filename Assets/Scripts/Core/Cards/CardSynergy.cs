using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>How a draft card would combine with the cards already taken, for the intermission's loadout preview.</summary>
    public static class CardSynergy
    {
        /// <summary>Cards already taken that touch the same thing as <paramref name="card"/> (same stat, or same effect).</summary>
        public static List<CardDefinition> Overlapping(CardDefinition card, IReadOnlyList<CardDefinition> active)
        {
            List<CardDefinition> found = new List<CardDefinition>();
            if (card == null || active == null)
            {
                return found;
            }

            foreach (CardDefinition other in active)
            {
                if (other == null || other == card)
                {
                    continue;
                }

                bool sameStat = card.EffectKind == CardEffectKind.StatMultiplier &&
                                other.EffectKind == CardEffectKind.StatMultiplier && other.TargetStat == card.TargetStat;
                bool sameEffect = card.EffectKind != CardEffectKind.StatMultiplier && other.EffectKind == card.EffectKind;
                if (sameStat || sameEffect)
                {
                    found.Add(other);
                }
            }

            return found;
        }

        /// <summary>Product of every stat multiplier on <paramref name="stat"/> once <paramref name="card"/> is added.</summary>
        public static float CombinedMultiplier(CardDefinition card, IReadOnlyList<CardDefinition> active, StatId stat)
        {
            float total = 1f;
            if (active != null)
            {
                foreach (CardDefinition other in active)
                {
                    if (other != null && other.EffectKind == CardEffectKind.StatMultiplier && other.TargetStat == stat)
                    {
                        total *= other.Multiplier;
                    }
                }
            }

            if (card != null && card.EffectKind == CardEffectKind.StatMultiplier && card.TargetStat == stat)
            {
                total *= card.Multiplier;
            }

            return total;
        }
    }
}
