using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// Everything the rules know about one kind of oni: its body, senses and speeds. A new kind is one entry in
    /// <see cref="OniArchetypeCatalog"/> (plus an <see cref="OniArchetype"/> value and, in the runtime, a look); no switch
    /// anywhere else has to learn about it.
    /// </summary>
    public sealed class OniArchetypeDefinition
    {
        public OniArchetype Id;

        /// <summary>Builds a fresh body each call: bodies are mutable and belong to one oni.</summary>
        public Func<BodySpec> Body;

        public Func<OniTuning> Tuning;

        public float PatrolSpeed;
        public float InvestigateSpeed;
        public float ChaseSpeed;

        /// <summary>Hits a barricade takes from one bash.</summary>
        public int BarricadeBashDamage = 1;

        /// <summary>Seconds between two bashes on a door.</summary>
        public float DoorBashCooldown = 1.35f;

        /// <summary>
        /// How this kind tires (a fresh one per oni): the breathing kinds have <see cref="OniStamina"/> with their numbers (all three still
        /// the defaults); a kind that never tires gives <see cref="Tireless"/>, and null means the same.
        /// </summary>
        public Func<IEndurance> Endurance = () => new OniStamina(OniStaminaSpec.Default());
    }

    public static class OniArchetypeCatalog
    {
        // Speeds are 10% under the original 2.8 / 3.6 / 5.1, so a player who keeps running (4.6 m/s) is not caught up with.
        private static readonly OniArchetypeDefinition[] all =
        {
            new OniArchetypeDefinition
            {
                Id = OniArchetype.Standard,
                Body = BodySpec.Oni,
                Tuning = () => new OniTuning(),
                PatrolSpeed = 2.52f,
                InvestigateSpeed = 3.24f,
                ChaseSpeed = 4.59f
            },
            new OniArchetypeDefinition
            {
                Id = OniArchetype.Breaker,
                Body = BodySpec.Breaker,
                Tuning = OniTuning.Breaker,
                PatrolSpeed = 2.15f,
                InvestigateSpeed = 2.85f,
                ChaseSpeed = 4.15f,
                BarricadeBashDamage = 2,
                DoorBashCooldown = 1.0f
            },
            new OniArchetypeDefinition
            {
                Id = OniArchetype.Stalker,
                Body = BodySpec.Stalker,
                Tuning = OniTuning.Stalker,
                PatrolSpeed = 2.65f,
                InvestigateSpeed = 3.45f,
                ChaseSpeed = 4.85f
            }
        };

        public static IReadOnlyList<OniArchetypeDefinition> All => all;

        /// <summary>The definition for <paramref name="id"/>; an id without an entry is a standard oni.</summary>
        public static OniArchetypeDefinition For(OniArchetype id)
        {
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Id == id)
                {
                    return all[i];
                }
            }

            return all[0];
        }
    }
}
