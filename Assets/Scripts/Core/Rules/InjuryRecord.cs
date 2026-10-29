using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>Kinds of injury. Only one so far; the per-body-part injuries in B-021 add more.</summary>
    public enum InjuryKind { Wound }

    /// <summary>One injury a player carries, kept apart from the modifiers it causes so it can follow them to another floor.</summary>
    public struct InjuryRecord
    {
        public InjuryKind Kind;
        public string Source;

        /// <summary>Whether this kind may follow the player to the next floor (when the difficulty carries injuries over).</summary>
        public bool CarriesOver => true;
    }

    public static class InjuryRecords
    {
        /// <summary>The injuries currently on <paramref name="modifiers"/> (one record per injury).</summary>
        public static List<InjuryRecord> Read(StatModifiers modifiers)
        {
            List<InjuryRecord> records = new List<InjuryRecord>();
            modifiers.ForEach(m =>
            {
                // Each injury is one regen + one speed modifier; count it once.
                if (m.Tag == Injuries.Tag && m.Stat == StatId.StaminaRegen)
                {
                    records.Add(new InjuryRecord { Kind = InjuryKind.Wound, Source = m.Source });
                }
            });

            return records;
        }

        /// <summary>Puts the injuries back on <paramref name="modifiers"/>.</summary>
        public static void Apply(StatModifiers modifiers, IReadOnlyList<InjuryRecord> records)
        {
            if (records == null)
            {
                return;
            }

            foreach (InjuryRecord record in records)
            {
                Injuries.Apply(modifiers, record.Source);
            }
        }
    }
}
