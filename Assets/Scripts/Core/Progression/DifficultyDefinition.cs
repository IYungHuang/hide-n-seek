using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// One difficulty as data: a stable id (saves and unlocks refer to it), the names shown on the menu, and the run-wide
    /// rule values. A new difficulty is a new entry in <see cref="DifficultyCatalog"/>; code reads the values, never the id.
    /// </summary>
    public sealed class DifficultyDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public string Summary { get; }

        /// <summary>Injuries left at the end of a floor are still there when the next floor starts.</summary>
        public bool InjuriesCarryOver { get; }

        /// <summary>HP is full again at every floor's start.</summary>
        public bool RefillHealthEachFloor { get; }

        /// <summary>Medical items on the belt can be used on injuries in the intermission.</summary>
        public bool IntermissionTreatment { get; }

        /// <summary>How readily a push turns into escape progress in a grab (1 = the tuning as written; higher = easier).</summary>
        public float GrabEase { get; }

        public DifficultyDefinition(
            string id,
            string name,
            string summary,
            bool injuriesCarryOver,
            bool refillHealthEachFloor,
            bool intermissionTreatment,
            float grabEase = 1f)
        {
            Id = id;
            Name = name;
            Summary = summary;
            InjuriesCarryOver = injuriesCarryOver;
            RefillHealthEachFloor = refillHealthEachFloor;
            IntermissionTreatment = intermissionTreatment;
            GrabEase = grabEase > 0f ? grabEase : 1f;
        }
    }

    /// <summary>Every difficulty in menu order. Standard keeps D-016 (every floor starts clean); Harsh keeps injuries (D-018).</summary>
    public static class DifficultyCatalog
    {
        public static readonly DifficultyDefinition Standard = new DifficultyDefinition(
            "standard", "標準", "每層開始 HP 回滿、傷勢清除",
            injuriesCarryOver: false, refillHealthEachFloor: true, intermissionTreatment: false,
            // Playtest 2026-10-29: escapes were ~9 %; the user wants about +20 points here and +10 on Harsh. Tune by CSV.
            grabEase: 1.5f);

        public static readonly DifficultyDefinition Harsh = new DifficultyDefinition(
            "harsh", "嚴苛", "傷勢跨層保留，只能用醫療道具或卡片移除",
            injuriesCarryOver: true, refillHealthEachFloor: true, intermissionTreatment: true,
            grabEase: 1.25f);

        private static readonly List<DifficultyDefinition> all = new List<DifficultyDefinition> { Standard, Harsh };

        public static IReadOnlyList<DifficultyDefinition> All => all;

        public static DifficultyDefinition Default => Standard;

        /// <summary>The difficulty with this id, or null.</summary>
        public static DifficultyDefinition Find(string id)
        {
            foreach (DifficultyDefinition definition in all)
            {
                if (definition.Id == id)
                {
                    return definition;
                }
            }

            return null;
        }

        /// <summary>The next one in menu order, wrapping round (for a menu toggle).</summary>
        public static DifficultyDefinition Next(DifficultyDefinition current)
        {
            int index = all.IndexOf(current);
            return all[(index + 1) % all.Count];
        }
    }
}
