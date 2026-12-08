using System;

namespace HideNSeek.Core
{
    public enum ReconfigPhase
    {
        Idle,
        Warning,
        Spreading,
        Swapping,
        Closing
    }

    /// <summary>Numbers and motion of a floor's reconfiguration (moving rooms, D-075).</summary>
    public static class ReconfigRules
    {
        /// <summary>Seconds from the start of the floor to the start of the first move.</summary>
        public const float FirstDelay = 60f;
        /// <summary>Seconds from the end of one closing to the start of the next move.</summary>
        public const float NextDelay = 120f;
        public const float WarningSeconds = 10f;
        public const float SpreadSeconds = 6f;
        /// <summary>The rooms that change place move while the floor is spread apart.</summary>
        public const float SwapSeconds = 6f;
        public const float CloseSeconds = 6f;
        /// <summary>Gap between neighbouring rooms when fully apart, metres.</summary>
        public const float SpreadGap = 4.4f;
        public const float RoomWidth = 13f;
        /// <summary>The platform takes this long to reach its cruising speed: gentle, a standing body is not toppled.</summary>
        public const float RampUpSeconds = 0.8f;
        /// <summary>The platform stops in this long: harder than it starts, so docking is felt.</summary>
        public const float DockSeconds = 0.4f;

        /// <summary>How many times a floor reconfigures: none on floors 1-2, once on 3-5, twice from 6.</summary>
        public static int CountFor(int floor)
        {
            if (floor <= 2)
            {
                return 0;
            }

            return floor <= 5 ? 1 : 2;
        }

        /// <summary>Floors with a second reconfiguration (Floor 6+) spawn a LayoutScanner in the maze (B-029 Plan 4).</summary>
        public static bool SpawnsLayoutScanner(int floor) => CountFor(floor) >= 2;

        /// <summary>True when a floor should place one LayoutScanner (Floor 6+ and no player already carries one).</summary>
        public static bool ShouldSpawnLayoutScanner(int floor, bool anyPlayerHasScanner) =>
            SpawnsLayoutScanner(floor) && !anyPlayerHasScanner;

        /// <summary>
        /// Fraction (0..1) of the way after <paramref name="t"/> seconds of a move that takes <paramref name="seconds"/>:
        /// a trapezoid of speed, rising over <see cref="RampUpSeconds"/>, cruising, falling to 0 over <see cref="DockSeconds"/>.
        /// The cruise speed is whatever covers the whole way in the time; peak stop deceleration is
        /// <see cref="RampUpSeconds"/> / <see cref="DockSeconds"/> times the peak start acceleration.
        /// </summary>
        public static float Travel01(float t, float seconds)
        {
            if (t <= 0f)
            {
                return 0f;
            }

            if (t >= seconds)
            {
                return 1f;
            }

            float ramp = RampUpSeconds;
            float dock = DockSeconds;
            float cruise = 1f / (seconds - 0.5f * ramp - 0.5f * dock);
            float dockStart = seconds - dock;
            if (t < ramp)
            {
                return 0.5f * cruise * t * t / ramp;
            }

            float distanceRamp = 0.5f * cruise * ramp;
            if (t < dockStart)
            {
                return distanceRamp + cruise * (t - ramp);
            }

            float distanceCruise = distanceRamp + cruise * (dockStart - ramp);
            float u = t - dockStart;
            return distanceCruise + cruise * u - 0.5f * cruise * u * u / dock;
        }
    }

    /// <summary>The clock of one floor's reconfigurations. The caller ticks it only while the simulation runs.</summary>
    public sealed class ReconfigSchedule
    {
        private readonly int total;
        private float clock;

        public ReconfigSchedule(int floor)
        {
            total = ReconfigRules.CountFor(floor);
            Phase = ReconfigPhase.Idle;
            clock = total > 0 ? ReconfigRules.FirstDelay - ReconfigRules.WarningSeconds : float.PositiveInfinity;
        }

        public ReconfigPhase Phase { get; private set; }

        /// <summary>Moves that have closed again.</summary>
        public int Done { get; private set; }

        /// <summary>Seconds left in the current phase.</summary>
        public float Remaining => clock;

        public bool IsMoving => Phase == ReconfigPhase.Spreading || Phase == ReconfigPhase.Closing;

        public bool IsApart => Spread01 > 0f;

        /// <summary>0 = rooms touch, 1 = fully apart.</summary>
        public float Spread01
        {
            get
            {
                switch (Phase)
                {
                    case ReconfigPhase.Spreading:
                        return ReconfigRules.Travel01(ReconfigRules.SpreadSeconds - clock, ReconfigRules.SpreadSeconds);
                    case ReconfigPhase.Swapping:
                        return 1f;
                    case ReconfigPhase.Closing:
                        return 1f - ReconfigRules.Travel01(ReconfigRules.CloseSeconds - clock, ReconfigRules.CloseSeconds);
                    default:
                        return 0f;
                }
            }
        }

        /// <summary>Jumps straight to the warning (test hook and the director's manual trigger).</summary>
        public void TriggerNow()
        {
            if (Phase == ReconfigPhase.Idle && Done < total)
            {
                Phase = ReconfigPhase.Warning;
                clock = ReconfigRules.WarningSeconds;
            }
        }

        public void Tick(float dt)
        {
            if (dt <= 0f)
            {
                return;
            }

            float left = dt;
            // Each pass either uses all of the time or finishes one phase; the number of phases is small.
            for (int guard = 0; guard < 16 && left > 0f; guard++)
            {
                if (Phase == ReconfigPhase.Idle && Done >= total)
                {
                    return;
                }

                float step = Math.Min(left, clock);
                clock -= step;
                left -= step;
                if (clock > 0f)
                {
                    return;
                }

                Advance();
            }
        }

        private void Advance()
        {
            switch (Phase)
            {
                case ReconfigPhase.Idle:
                    Phase = ReconfigPhase.Warning;
                    clock = ReconfigRules.WarningSeconds;
                    break;
                case ReconfigPhase.Warning:
                    Phase = ReconfigPhase.Spreading;
                    clock = ReconfigRules.SpreadSeconds;
                    break;
                case ReconfigPhase.Spreading:
                    Phase = ReconfigPhase.Swapping;
                    clock = ReconfigRules.SwapSeconds;
                    break;
                case ReconfigPhase.Swapping:
                    Phase = ReconfigPhase.Closing;
                    clock = ReconfigRules.CloseSeconds;
                    break;
                default:
                    Done++;
                    Phase = ReconfigPhase.Idle;
                    clock = Done < total
                        ? ReconfigRules.NextDelay - ReconfigRules.WarningSeconds
                        : float.PositiveInfinity;
                    break;
            }
        }
    }
}
