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

        /// <summary>
        /// How much harder one bash on a cracked wall hits than a survivor's kick (D-082, the user's rule 2026-11-08: a Breaker needs half the
        /// effort of a survivor, every other kind the same): 2 for the Breaker (3 blows), 1 for the rest (5 blows). A stated value, not a measurement.
        /// </summary>
        public float CrackBlowFactor = 1f;

        /// <summary>
        /// The heavy onis' punch (Mixamo "Zombie Punching", the 36-frame cut of <c>HeavyOni_CrackBash</c>), measured on the heavy model playing it in
        /// the game (<c>OniCrackBashShotsTests.MeasureBashClips</c>, 2026-11-08, the clip stepped a frame at a time): the fist is furthest ahead
        /// of the body's axis at 0.900 s (frame 27 of 36, the user's contact moment) with the knuckles 1.42 m ahead of it at scale 1.
        /// </summary>
        public const float PunchContactSeconds = 0.9f;
        public const float PunchReach = 1.42f;

        /// <summary>
        /// The Stalker's kick (Mixamo "Zombie Kicking", <c>Stalker_CrackKick</c>), measured the same way: the toe is furthest ahead at 0.667 s
        /// (frame 20 of 36; Blender's frame 27 of the file) with the toe tip 1.04 m ahead of the axis.
        /// </summary>
        public const float KickContactSeconds = 0.667f;
        public const float KickReach = 1.04f;

        /// <summary>
        /// Seconds into the bash clip's loop (<see cref="CrackRules.KickSeconds"/> long) at which the fist or toe is furthest ahead: the moment
        /// the blow on a cracked wall lands (D-082, Task 5b). Data of the clip the kind plays (the heavy onis' punch, the Stalker's kick), measured
        /// on the clip in the game; the rules never read the animator.
        /// </summary>
        public float CrackBashContactSeconds = PunchContactSeconds;

        /// <summary>
        /// Metres from the body's axis to the fist or toe at the moment of contact, for the model at scale 1 (measured on the clip played on
        /// the model, in the oni's frame). The oni stands this far times its model's scale from the wall's face so the blow meets the face.
        /// </summary>
        public float CrackBashReach = PunchReach;

        /// <summary>
        /// Metres over the floor the fist or toe is at the moment of contact, for this kind's model as the game draws it (the wrist or ankle bone
        /// at the furthest reach, <c>OniCrackBashShotsTests.BashShots</c>, one run, 2026-11-08: Standard 1.42, Breaker 1.29, Stalker 0.96; the
        /// overhead punch is still coming down at that frame, so a frame either side moves it by about 0.1 m). Where the crater is made, and
        /// whether a blow lands on the sector sign (<c>CrackedWall</c>).
        /// </summary>
        public float CrackBashHeight = 1.42f;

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
                DoorBashCooldown = 1.0f,
                CrackBlowFactor = 2f,
                CrackBashHeight = 1.29f
            },
            new OniArchetypeDefinition
            {
                Id = OniArchetype.Stalker,
                Body = BodySpec.Stalker,
                Tuning = OniTuning.Stalker,
                PatrolSpeed = 2.65f,
                InvestigateSpeed = 3.45f,
                ChaseSpeed = 4.85f,
                CrackBashContactSeconds = OniArchetypeDefinition.KickContactSeconds,
                CrackBashReach = OniArchetypeDefinition.KickReach,
                CrackBashHeight = 0.96f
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
