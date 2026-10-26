namespace HideNSeek.Core
{
    /// <summary>
    /// Level of detail and tactical intelligence revealed on the overhead map preview.
    /// Default state hides tactical advantages; perks unlock specific reconnaissance layers.
    /// </summary>
    public sealed class MapIntel
    {
        /// <summary>Whether the exit marker is marked on the map preview.</summary>
        public bool RevealExit { get; set; }

        /// <summary>Whether pickup items (injectors, beacons) are visible on the map preview.</summary>
        public bool RevealPickups { get; set; }

        /// <summary>Whether Oni thermal positions are shown on the map preview.</summary>
        public bool RevealOnis { get; set; }

        /// <summary>Whether rooms with floor hazard spikes are highlighted on the map preview.</summary>
        public bool RevealHazards { get; set; }

        public void Reset()
        {
            RevealExit = false;
            RevealPickups = false;
            RevealOnis = false;
            RevealHazards = false;
        }

        public void ApplyCard(CardDefinition card)
        {
            if (card == null) return;
            switch (card.EffectKind)
            {
                case CardEffectKind.MapRevealExit:
                    RevealExit = true;
                    break;
                case CardEffectKind.MapRevealPickups:
                    RevealPickups = true;
                    break;
                case CardEffectKind.MapRevealOnis:
                    RevealOnis = true;
                    break;
                case CardEffectKind.MapRevealHazards:
                    RevealHazards = true;
                    break;
            }
        }
    }
}
