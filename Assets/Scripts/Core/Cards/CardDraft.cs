using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    public static class CardDraft
    {
        /// <summary>
        /// Deals a set of distinct cards from the pool using the provided random generator.
        /// </summary>
        public static List<CardDefinition> Deal(IRandom random, int count = 3, IReadOnlyList<CardDefinition> existingCards = null)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            List<CardDefinition> available = new List<CardDefinition>(CardPool.AllCards);

            // Filter out already chosen cards if not stacking
            if (existingCards != null && existingCards.Count > 0)
            {
                HashSet<string> existingIds = new HashSet<string>();
                for (int i = 0; i < existingCards.Count; i++)
                {
                    existingIds.Add(existingCards[i].Id);
                }

                // Only remove if there are still enough cards left to offer
                if (available.Count - existingIds.Count >= count)
                {
                    available.RemoveAll(c => existingIds.Contains(c.Id));
                }
            }

            int targetCount = Math.Min(count, available.Count);
            List<CardDefinition> dealt = new List<CardDefinition>(targetCount);

            for (int i = 0; i < targetCount; i++)
            {
                int index = random.NextInt(available.Count);
                dealt.Add(available[index]);
                available.RemoveAt(index);
            }

            return dealt;
        }
    }
}
