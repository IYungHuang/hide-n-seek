using System.Collections.Generic;

namespace HideNSeek.Core
{
    public enum StatId
    {
        StaminaRegen,
        MoveSpeed
    }

    /// <summary>A multiplier on one stat. Durations and triggers are added when a second need appears.</summary>
    public sealed class Modifier
    {
        public StatId Stat;
        public float Multiplier;

        /// <summary>What created it (e.g. "spikes", a card id). Informational.</summary>
        public string Source;

        /// <summary>Removal group (e.g. <see cref="Injuries.Tag"/>): a cure removes every modifier with its tag.</summary>
        public string Tag;
    }

    /// <summary>Per-run modifier set. Rules read <see cref="Multiplier"/>; they never know what created a modifier.</summary>
    public sealed class StatModifiers
    {
        private readonly List<Modifier> modifiers = new List<Modifier>();

        public int Count => modifiers.Count;

        public void Add(Modifier modifier) => modifiers.Add(modifier);

        public float Multiplier(StatId stat)
        {
            float result = 1f;
            for (int i = 0; i < modifiers.Count; i++)
            {
                if (modifiers[i].Stat == stat)
                {
                    result *= modifiers[i].Multiplier;
                }
            }

            return result;
        }

        public int CountWith(StatId stat, string tag)
        {
            int count = 0;
            for (int i = 0; i < modifiers.Count; i++)
            {
                if (modifiers[i].Stat == stat && modifiers[i].Tag == tag)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Removes every modifier carrying <paramref name="tag"/>; returns how many were removed.</summary>
        public int RemoveByTag(string tag)
        {
            return modifiers.RemoveAll(m => m.Tag == tag);
        }

        public void ForEach(System.Action<Modifier> visit)
        {
            for (int i = 0; i < modifiers.Count; i++)
            {
                visit(modifiers[i]);
            }
        }

        public void Clear() => modifiers.Clear();
    }

    /// <summary>Spike injury: slower stamina recovery and slower movement, until cured. One injury = one pair of modifiers.</summary>
    public static class Injuries
    {
        public const string Tag = "Injury";
        public const float RegenMultiplier = 0.8f;
        public const float SpeedMultiplier = 0.93f;

        public static void Apply(StatModifiers modifiers, string source)
        {
            modifiers.Add(new Modifier { Stat = StatId.StaminaRegen, Multiplier = RegenMultiplier, Source = source, Tag = Tag });
            modifiers.Add(new Modifier { Stat = StatId.MoveSpeed, Multiplier = SpeedMultiplier, Source = source, Tag = Tag });
        }

        public static int Count(StatModifiers modifiers) => modifiers.CountWith(StatId.StaminaRegen, Tag);
    }
}
