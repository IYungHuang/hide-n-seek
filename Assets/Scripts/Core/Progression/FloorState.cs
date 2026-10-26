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

        public FloorState(int floorNumber, ulong runSeed)
        {
            FloorNumber = Math.Max(1, floorNumber);
            FloorSeed = SeededRandom.Derive(runSeed, (ulong)FloorNumber).NextUInt64();

            // Progressive grid size: 4x4 up to floor 3, 4x5 for floor 4-5, 5x5 for floor 6+
            if (FloorNumber <= 3)
            {
                GridWidth = 4;
                GridHeight = 4;
            }
            else if (FloorNumber <= 5)
            {
                GridWidth = 4;
                GridHeight = 5;
            }
            else
            {
                GridWidth = 5;
                GridHeight = 5;
            }

            // Oni count: 1 on floor 1, 2 on floor 2-3, 3 on floor 4+
            if (FloorNumber == 1)
            {
                OniCount = 1;
            }
            else if (FloorNumber <= 3)
            {
                OniCount = 2;
            }
            else
            {
                OniCount = 3;
            }

            // Oni speed multiplier: +3% per floor beyond floor 1, capped at 1.45x
            OniSpeedMultiplier = Math.Min(1.45f, 1.0f + 0.03f * (FloorNumber - 1));

            // Spike timer: 9.0s on floor 1, 8.0s on floor 2, down to min 5.5s
            float safe = 9.0f - 0.4f * (FloorNumber - 1);
            SpikeSafeSeconds = Math.Max(5.5f, safe);

            // Pickup count: 3 on floor 1, 2 on floors 2-3, 3 on higher floors
            PickupCount = FloorNumber == 1 ? 3 : (FloorNumber <= 3 ? 2 : 3);
        }
    }
}
