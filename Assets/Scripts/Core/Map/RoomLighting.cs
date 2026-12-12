using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// Per-room lighting mode (Plan C, 2026-12-11 / B-022).
    /// </summary>
    public enum RoomLightMode
    {
        Normal = 0,
        Flicker = 1,
        Blackout = 2,
        SteamHaze = 3
    }

    /// <summary>
    /// Deterministic flickering light waveform driven by room seed and elapsed time.
    /// Cycles through bright phase (1.8-3.2s) -> two rapid warning flickers (0.35s) -> dark phase (1.2-2.0s).
    /// </summary>
    public static class LightFlickerPattern
    {
        public static float Sample(ulong seed, float elapsedSeconds)
        {
            float brightDuration = 1.8f + ((seed & 0xFFUL) / 255f) * 1.4f;
            float darkDuration = 1.2f + (((seed >> 8) & 0xFFUL) / 255f) * 0.8f;
            const float warnDuration = 0.35f;
            float period = brightDuration + warnDuration + darkDuration;

            float phaseOffset = (((seed >> 16) & 0xFFUL) / 255f) * period;
            float t = (elapsedSeconds + phaseOffset) % period;
            if (t < 0f)
            {
                t += period;
            }

            if (t < brightDuration)
            {
                return 0.85f;
            }

            float warnT = t - brightDuration;
            if (warnT < warnDuration)
            {
                // Two quick warning dips inside 0.35 s
                float pulse = (warnT / warnDuration) * 2f;
                float frac = pulse - (float)Math.Floor(pulse);
                return frac < 0.45f ? 0.20f : 0.85f;
            }

            return 0.10f;
        }
    }

    /// <summary>
    /// Pure-logic per-room lighting state, breaker switch rules and haze optical density.
    /// </summary>
    public sealed class RoomLightingState
    {
        public const float DefaultNormalAmbient = 0.85f;
        public const float DefaultBlackoutAmbient = 0.05f;
        public const float DefaultHazeAmbient = 0.65f;
        public const float DefaultHazeOpticalDensity = 0.18f;
        public const float BreakerCooldownSeconds = 4.0f;
        public const float BreakerNoiseLevel = 0.45f;

        public RoomLightMode Mode { get; private set; }
        public ulong FlickerSeed { get; }
        public float HazeDensity { get; private set; }
        public bool HasBreakerSwitch { get; }
        public float LastToggleTime { get; private set; } = -100f;

        public RoomLightingState(RoomLightMode mode, ulong flickerSeed = 1UL)
        {
            Mode = mode;
            FlickerSeed = flickerSeed;
            HazeDensity = mode == RoomLightMode.SteamHaze ? DefaultHazeOpticalDensity : 0f;
            // Flicker rooms are shorted-out and cannot be toggled; Normal & Blackout rooms have working breaker switches.
            HasBreakerSwitch = mode == RoomLightMode.Normal || mode == RoomLightMode.Blackout;
        }

        public float BaseAmbient
        {
            get
            {
                switch (Mode)
                {
                    case RoomLightMode.Blackout:
                        return DefaultBlackoutAmbient;
                    case RoomLightMode.SteamHaze:
                        return DefaultHazeAmbient;
                    default:
                        return DefaultNormalAmbient;
                }
            }
        }

        public float SwitchCooldownRemaining(float nowSeconds) =>
            Math.Max(0f, (LastToggleTime + BreakerCooldownSeconds) - nowSeconds);

        public float CurrentLightLevel(float elapsedSeconds)
        {
            if (Mode == RoomLightMode.Flicker)
            {
                return LightFlickerPattern.Sample(FlickerSeed, elapsedSeconds);
            }

            return BaseAmbient;
        }

        public bool TryToggleBreaker(float nowSeconds, out float noiseLevel)
        {
            noiseLevel = 0f;
            if (!HasBreakerSwitch || SwitchCooldownRemaining(nowSeconds) > 0f)
            {
                return false;
            }

            Mode = Mode == RoomLightMode.Blackout ? RoomLightMode.Normal : RoomLightMode.Blackout;
            LastToggleTime = nowSeconds;
            noiseLevel = BreakerNoiseLevel;
            return true;
        }

        /// <summary>External override hook for future floor events or advanced oni abilities (Plan C decision #2).</summary>
        public void ForceSetMode(RoomLightMode mode)
        {
            Mode = mode;
            HazeDensity = mode == RoomLightMode.SteamHaze ? DefaultHazeOpticalDensity : 0f;
        }
    }

    /// <summary>
    /// Pure-logic visibility scaling for light levels, flashlight exposure, steam haze, and dark-room strobe bonus.
    /// </summary>
    public static class LightVisibilityRules
    {
        public const float FlashlightMinExposureLight = 0.75f;
        public const float DarkStrobeThreshold = 0.15f;
        public const float DefaultDarkStrobeBonus = 1.20f;

        public static float EffectiveVisionRange(
            OniArchetype archetype,
            float baseRange,
            float targetLightLevel,
            bool targetFlashlightOn,
            float hazeOpticalDepth,
            float closeSenseRange = 1.5f)
        {
            float light = targetFlashlightOn
                ? Math.Max(targetLightLevel, FlashlightMinExposureLight)
                : targetLightLevel;

            float factor = LightRatio(archetype, light);
            float range = baseRange * factor;
            if (hazeOpticalDepth > 0f)
            {
                range *= (float)Math.Exp(-hazeOpticalDepth * 0.45f);
            }

            return Math.Max(closeSenseRange, range);
        }

        public static float LightRatio(OniArchetype archetype, float lightLevel)
        {
            float darkRatio;
            float dimRatio;
            switch (archetype)
            {
                case OniArchetype.Breaker:
                    darkRatio = 0.20f;
                    dimRatio = 0.55f;
                    break;
                case OniArchetype.Stalker:
                    darkRatio = 0.35f;
                    dimRatio = 0.75f;
                    break;
                default:
                    darkRatio = 0.22f;
                    dimRatio = 0.60f;
                    break;
            }

            if (lightLevel <= 0.10f)
            {
                return darkRatio;
            }

            if (lightLevel <= 0.35f)
            {
                float t = (lightLevel - 0.10f) / 0.25f;
                return darkRatio + (dimRatio - darkRatio) * t;
            }

            if (lightLevel < 0.70f)
            {
                float t = (lightLevel - 0.35f) / 0.35f;
                return dimRatio + (1.00f - dimRatio) * t;
            }

            return 1.00f;
        }

        public static float DarkStrobeBonusMultiplier(float roomLightLevel, float bonus = DefaultDarkStrobeBonus)
        {
            return roomLightLevel <= DarkStrobeThreshold ? bonus : 1.0f;
        }
    }

    public readonly struct PlannedRoomLighting
    {
        public readonly RoomId Room;
        public readonly RoomLightMode Mode;
        public readonly ulong FlickerSeed;

        public PlannedRoomLighting(RoomId room, RoomLightMode mode, ulong flickerSeed)
        {
            Room = room;
            Mode = mode;
            FlickerSeed = flickerSeed;
        }
    }

    public static class RoomLightingPlanner
    {
        public static List<PlannedRoomLighting> Plan(
            IMapLayout layout,
            IReadOnlyCollection<RoomId> keepNormal,
            IRandom rng)
        {
            var result = new List<PlannedRoomLighting>();
            if (layout == null)
            {
                return result;
            }

            var ordered = new List<RoomId>(layout.Rooms);
            ordered.Sort((a, b) =>
            {
                int qCmp = a.Q.CompareTo(b.Q);
                return qCmp != 0 ? qCmp : a.R.CompareTo(b.R);
            });

            HashSet<RoomId> normalOnly = keepNormal != null ? new HashSet<RoomId>(keepNormal) : new HashSet<RoomId>();

            for (int i = 0; i < ordered.Count; i++)
            {
                RoomId room = ordered[i];
                ulong seed = (ulong)(room.Q * 73856093 ^ room.R * 19349663) + (ulong)(i + 1) * 1009UL;
                if (normalOnly.Contains(room) || rng == null)
                {
                    result.Add(new PlannedRoomLighting(room, RoomLightMode.Normal, seed));
                    continue;
                }

                float roll = rng.NextFloat();
                RoomLightMode mode;
                if (roll < 0.45f)
                {
                    mode = RoomLightMode.Normal;
                }
                else if (roll < 0.65f)
                {
                    mode = RoomLightMode.Blackout;
                }
                else if (roll < 0.85f)
                {
                    mode = RoomLightMode.Flicker;
                }
                else
                {
                    mode = RoomLightMode.SteamHaze;
                }

                result.Add(new PlannedRoomLighting(room, mode, seed));
            }

            return result;
        }
    }
}
