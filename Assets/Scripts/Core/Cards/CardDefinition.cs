namespace HideNSeek.Core
{
    public enum CardEffectKind
    {
        StatMultiplier,
        CleanseInjuryOnFloorStart,
        SpikeSafeBonus,
        QuietDoor,
        StationaryRegenDouble,
        MapRevealExit,
        MapRevealPickups,
        MapRevealOnis,
        MapRevealHazards
    }

    /// <summary>
    /// Passive card perk selected by the player between floors.
    /// </summary>
    public sealed class CardDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public CardEffectKind EffectKind { get; }
        public StatId TargetStat { get; }
        public float Multiplier { get; }
        public float BonusValue { get; }

        public CardDefinition(
            string id,
            string name,
            string description,
            CardEffectKind effectKind,
            StatId targetStat = StatId.StaminaRegen,
            float multiplier = 1f,
            float bonusValue = 0f)
        {
            Id = id;
            Name = name;
            Description = description;
            EffectKind = effectKind;
            TargetStat = targetStat;
            Multiplier = multiplier;
            BonusValue = bonusValue;
        }

        public void ApplyToModifiers(StatModifiers modifiers)
        {
            if (EffectKind == CardEffectKind.StatMultiplier)
            {
                modifiers.Add(new Modifier
                {
                    Stat = TargetStat,
                    Multiplier = Multiplier,
                    Source = Id,
                    Tag = "Card"
                });
            }
        }
    }
}
