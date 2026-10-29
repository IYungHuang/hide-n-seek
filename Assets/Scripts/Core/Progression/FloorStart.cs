using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// What a player starts a floor with once the round reset has cleared every modifier: the taken cards' stat changes,
    /// then the injuries the difficulty carries over, then floor-start cards (cleanse). Engine-free, so the whole order is
    /// testable; the runtime only calls it.
    /// </summary>
    public static class FloorStart
    {
        /// <summary>
        /// Applies the floor start to <paramref name="modifiers"/>. <paramref name="carried"/> holds the injuries the
        /// player started this floor with; a cleanse empties it for good.
        /// </summary>
        public static void Apply(StatModifiers modifiers, RunState run, List<InjuryRecord> carried)
        {
            if (modifiers == null || run == null)
            {
                return;
            }

            foreach (CardDefinition card in run.ActiveCards)
            {
                card.ApplyToModifiers(modifiers);
            }

            if (run.Difficulty.InjuriesCarryOver && carried != null)
            {
                InjuryRecords.Apply(modifiers, carried);
            }

            if (run.ActiveCards.Exists(c => c.EffectKind == CardEffectKind.CleanseInjuryOnFloorStart))
            {
                modifiers.RemoveByTag(Injuries.Tag);
                carried?.Clear();
            }
        }

        /// <summary>The injuries to take into the next floor: all that carry over on this difficulty, none otherwise.</summary>
        public static List<InjuryRecord> Carry(StatModifiers modifiers, DifficultyDefinition difficulty)
        {
            List<InjuryRecord> carried = new List<InjuryRecord>();
            if (modifiers == null || difficulty == null || !difficulty.InjuriesCarryOver)
            {
                return carried;
            }

            foreach (InjuryRecord record in InjuryRecords.Read(modifiers))
            {
                if (record.CarriesOver)
                {
                    carried.Add(record);
                }
            }

            return carried;
        }
    }
}
