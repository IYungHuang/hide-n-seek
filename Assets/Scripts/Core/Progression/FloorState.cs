using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// Configuration and deterministic rules for a single floor in an endless run.
    /// Derived strictly from the master run seed and floor number.
    /// </summary>
    public sealed class FloorState
    {
        public int FloorNumber { get; }
        public ulong FloorSeed { get; }
        public int GridWidth { get; }
        public int GridHeight { get; }
        public int OniCount { get; }
        public float OniSpeedMultiplier { get; }
        public float SpikeSafeSeconds { get; }
        public int PickupCount { get; }
        public float CarveRatio { get; }
        public float LoopRatio { get; }

        public bool IsTutorial => FloorNumber == 0;
        public bool SpikesEnabled => FloorNumber > 0;

        public FloorState(int floorNumber, ulong runSeed)
        {
            FloorNumber = Math.Max(0, floorNumber);
            FloorSeed = SeededRandom.Derive(runSeed, (ulong)FloorNumber).NextUInt64();

            IRandom rng = new SeededRandom(FloorSeed);

            if (FloorNumber == 0)
            {
                GridWidth = 3;
                GridHeight = 2;
                CarveRatio = 0.0f;
                LoopRatio = 0.50f;
                OniCount = 1;
                OniSpeedMultiplier = 0.65f;
                SpikeSafeSeconds = 20f;
                PickupCount = 3;
                return;
            }

            // Progressive and varied grid size
            if (FloorNumber == 1)
            {
                GridWidth = 4;
                GridHeight = 4;
                CarveRatio = 0.0f;  // Full 4x4 honeycomb on introductory floor
                LoopRatio = 0.40f;  // Ample loops for first floor
            }
            else if (FloorNumber <= 3)
            {
                // Can be 4x4 or 3x5
                bool alternate = rng.NextInt(2) == 0;
                GridWidth = alternate ? 3 : 4;
                GridHeight = alternate ? 5 : 4;
                CarveRatio = 0.14f;
                LoopRatio = 0.35f;
            }
            else if (FloorNumber <= 5)
            {
                bool alternate = rng.NextInt(2) == 0;
                GridWidth = alternate ? 4 : 5;
                GridHeight = alternate ? 5 : 4;
                CarveRatio = 0.16f;
                LoopRatio = 0.32f;
            }
            else
            {
                GridWidth = 5;
                GridHeight = 5;
                CarveRatio = 0.18f;
                LoopRatio = 0.30f;
            }

            // Oni count: 2 on floor 1-3 (maintains base 2-oni coop gameplay contract), 3 on floor 4+
            if (FloorNumber <= 3)
            {
                OniCount = 2;
            }
            else
            {
                OniCount = 3;
            }

            // Oni speed multiplier: +3% per floor beyond floor 1, capped at 1.45x
            OniSpeedMultiplier = Math.Min(1.45f, 1.0f + 0.03f * (FloorNumber - 1));

            // Spike timer: the same time in a room on every floor (D-041); 20 s since the user's playtest, 2026-11-09 (it was 16 s: an oni
            // was met within half a minute too often).
            SpikeSafeSeconds = 20f;

            // Pickup count: 3 on floor 1, 2 on floors 2-3, 3 on higher floors
            PickupCount = FloorNumber == 1 ? 3 : (FloorNumber <= 3 ? 2 : 3);
        }
    }
}
