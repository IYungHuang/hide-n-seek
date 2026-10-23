using System;

namespace HideNSeek.Core
{
    /// <summary>Tunable numbers for the oni's belief map and ambush. Only the 24 s trigger and the ~80/20 split are fixed by design.</summary>
    [Serializable]
    public sealed class BeliefTuning
    {
        /// <summary>Share of a room's mass that spreads to its neighbors per second.</summary>
        public float DiffusionPerSecond = 0.2f;

        /// <summary>How strongly a familiar player route biases diffusion: weight = 1 + HabitWeight x frequency.</summary>
        public float HabitWeight = 2f;

        public float HeardPullStrength = 0.6f;
        public float DoorPullStrength = 0.4f;

        /// <summary>A room only counts as searched after the oni has stayed this long.</summary>
        public float SearchDwellSeconds = 1f;

        public float ClearMovingPerSecond = 1.0f;
        public float ClearStillPerSecond = 2.0f;

        public float DistanceCost = 0.4f;
        public float GoalSharpness = 8f;

        /// <summary>Kept low on purpose: the ambush spot should be a likely door, not always the single best one.</summary>
        public float AmbushSharpness = 2f;

        public float AmbushAfterSeconds = 24f;
        public float AmbushHoldSeconds = 6f;

        /// <summary>The ambush spot is the oni's own room or one next to it, so walking there does not eat the 80/20 split.</summary>
        public int AmbushMaxRooms = 1;
    }
}
