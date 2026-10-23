using System;

namespace HideNSeek.Core
{
    /// <summary>Tunable numbers for the oni's belief map and ambush. Only the 24 s trigger and the ~80/20 split are fixed by design.</summary>
    [Serializable]
    public sealed class BeliefTuning
    {
        /// <summary>Share of a room's mass that spreads to its neighbors per second.</summary>
        public float DiffusionPerSecond = 0.3f;

        /// <summary>How strongly a familiar player route biases diffusion: weight = 1 + HabitWeight x frequency.</summary>
        public float HabitWeight = 2f;

        public float HeardPullStrength = 0.6f;
        public float DoorPullStrength = 0.4f;

        /// <summary>A room only counts as searched after the oni has stayed this long.</summary>
        public float SearchDwellSeconds = 1f;

        public float ClearMovingPerSecond = 0.4f;
        public float ClearStillPerSecond = 0.8f;

        public float DistanceCost = 0.15f;
        public float GoalSharpness = 2f;

        public float AmbushAfterSeconds = 24f;
        public float AmbushHoldSeconds = 6f;
    }
}
