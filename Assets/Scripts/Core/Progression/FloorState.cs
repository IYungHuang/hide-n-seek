using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// Configuration and deterministic rules for a single floor in an endless run.
    /// Derived strictly from the master run seed and floor number.
    /// </summary>
    public sealed class FloorState
    {
        public const int MaxFloor = 12;
        public const float MaxOniSpeedMultiplier = 1.25f;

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
        public bool IsFinalFloor => FloorNumber >= MaxFloor;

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

            // 12-floor growth curve (B-032): Floors 1-5 stay as tuned; Floors 6-12 scale toward 40 rooms / 7 onis.
            if (FloorNumber == 1)
            {
                GridWidth = 4;
                GridHeight = 4;
                CarveRatio = 0.0f;  // 16 rooms
                LoopRatio = 0.40f;
                OniCount = 2;
                PickupCount = 3;
            }
            else if (FloorNumber <= 3)
            {
                bool alternate = rng.NextInt(2) == 0;
                GridWidth = alternate ? 3 : 4;
                GridHeight = alternate ? 5 : 4;
                CarveRatio = 0.14f; // ~13-14 rooms
                LoopRatio = 0.35f;
                OniCount = 2;
                PickupCount = 2;
            }
            else if (FloorNumber <= 5)
            {
                bool alternate = rng.NextInt(2) == 0;
                GridWidth = alternate ? 4 : 5;
                GridHeight = alternate ? 5 : 4;
                CarveRatio = 0.16f; // ~17 rooms
                LoopRatio = 0.32f;
                OniCount = 3;
                PickupCount = 3;
            }
            else if (FloorNumber == 6)
            {
                GridWidth = 5;
                GridHeight = 5;
                CarveRatio = 0.18f; // 25 - 4 = 21 rooms
                LoopRatio = 0.30f;
                OniCount = 3;
                PickupCount = 3;
            }
            else if (FloorNumber == 7)
            {
                bool alternate = rng.NextInt(2) == 0;
                GridWidth = alternate ? 5 : 6;
                GridHeight = alternate ? 6 : 5;
                CarveRatio = 0.21f; // 30 - 6 = 24 rooms
                LoopRatio = 0.30f;
                OniCount = 4;
                PickupCount = 3;
            }
            else if (FloorNumber == 8)
            {
                bool alternate = rng.NextInt(2) == 0;
                GridWidth = alternate ? 5 : 6;
                GridHeight = alternate ? 6 : 5;
                CarveRatio = 0.11f; // 30 - 3 = 27 rooms
                LoopRatio = 0.30f;
                OniCount = 4;
                PickupCount = 4;
            }
            else if (FloorNumber == 9)
            {
                GridWidth = 6;
                GridHeight = 6;
                CarveRatio = 0.17f; // 36 - 6 = 30 rooms
                LoopRatio = 0.30f;
                OniCount = 5;
                PickupCount = 4;
            }
            else if (FloorNumber == 10)
            {
                bool alternate = rng.NextInt(2) == 0;
                GridWidth = alternate ? 6 : 7;
                GridHeight = alternate ? 7 : 6;
                CarveRatio = 0.22f; // 42 - 9 = 33 rooms
                LoopRatio = 0.30f;
                OniCount = 5;
                PickupCount = 5;
            }
            else if (FloorNumber == 11)
            {
                bool alternate = rng.NextInt(2) == 0;
                GridWidth = alternate ? 6 : 7;
                GridHeight = alternate ? 7 : 6;
                CarveRatio = 0.15f; // 42 - 6 = 36 rooms
                LoopRatio = 0.30f;
                OniCount = 6;
                PickupCount = 5;
            }
            else
            {
                GridWidth = 7;
                GridHeight = 7;
                CarveRatio = 0.19f; // 49 - 9 = 40 rooms
                LoopRatio = 0.30f;
                OniCount = 7;
                PickupCount = 6;
            }

            // Oni speed multiplier: +3% per floor beyond floor 1, capped at 1.25x from floor 10 onward (B-032).
            OniSpeedMultiplier = Math.Min(MaxOniSpeedMultiplier, 1.0f + 0.03f * (FloorNumber - 1));

            // Spike timer: the same time in a room on every floor (D-041); 20 s since the user's playtest, 2026-11-09.
            SpikeSafeSeconds = 20f;
        }
    }
}
