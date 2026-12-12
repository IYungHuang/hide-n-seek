using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// Floor surface categories (Plan B, 2026-12-11) driving footsteps acoustics, traction, and slide distance.
    /// </summary>
    public enum SurfaceKind
    {
        Concrete = 0,
        Water = 1,
        Gravel = 2,
        OilSlick = 3,
        MetalGrating = 4
    }

    /// <summary>
    /// Immutable acoustic and traction profile for one <see cref="SurfaceKind"/>.
    /// </summary>
    public readonly struct SurfaceProfile
    {
        public readonly SurfaceKind Kind;
        public readonly float CrouchNoise;
        public readonly float WalkNoise;
        public readonly float RunNoise;
        public readonly float LoudNoise;
        public readonly float TractionFactor;
        public readonly float SlideFrictionFactor;
        public readonly float SlideMaxSeconds;
        public readonly float SpeedCapFactor;
        public readonly float PropImpactNoiseFactor;
        public readonly int Priority;

        public SurfaceProfile(
            SurfaceKind kind,
            float crouchNoise,
            float walkNoise,
            float runNoise,
            float loudNoise,
            float tractionFactor,
            float slideFrictionFactor,
            float slideMaxSeconds,
            float speedCapFactor,
            float propImpactNoiseFactor,
            int priority)
        {
            Kind = kind;
            CrouchNoise = crouchNoise;
            WalkNoise = walkNoise;
            RunNoise = runNoise;
            LoudNoise = loudNoise;
            TractionFactor = tractionFactor;
            SlideFrictionFactor = slideFrictionFactor;
            SlideMaxSeconds = slideMaxSeconds;
            SpeedCapFactor = speedCapFactor;
            PropImpactNoiseFactor = propImpactNoiseFactor;
            Priority = priority;
        }

        public float NoiseFor(Gait gait, bool isMoving)
        {
            if (!isMoving)
            {
                return 0.05f;
            }

            switch (gait)
            {
                case Gait.Crouch:
                    return CrouchNoise;
                case Gait.Walk:
                    return WalkNoise;
                case Gait.Run:
                    return RunNoise;
                case Gait.Sprint:
                    return LoudNoise;
                default:
                    return WalkNoise;
            }
        }
    }

    public static class SurfaceCatalog
    {
        public static readonly SurfaceProfile Concrete = new SurfaceProfile(
            SurfaceKind.Concrete,
            crouchNoise: 0.05f, walkNoise: 0.10f, runNoise: 0.35f, loudNoise: 1.00f,
            tractionFactor: 1.00f, slideFrictionFactor: 1.00f, slideMaxSeconds: 1.20f,
            speedCapFactor: 1.00f, propImpactNoiseFactor: 1.0f, priority: 0);

        public static readonly SurfaceProfile Water = new SurfaceProfile(
            SurfaceKind.Water,
            crouchNoise: 0.12f, walkNoise: 0.30f, runNoise: 0.65f, loudNoise: 1.00f,
            tractionFactor: 0.88f, slideFrictionFactor: 0.80f, slideMaxSeconds: 1.20f,
            speedCapFactor: 0.94f, propImpactNoiseFactor: 1.2f, priority: 2);

        public static readonly SurfaceProfile Gravel = new SurfaceProfile(
            SurfaceKind.Gravel,
            crouchNoise: 0.10f, walkNoise: 0.18f, runNoise: 0.95f, loudNoise: 1.00f,
            tractionFactor: 0.92f, slideFrictionFactor: 1.35f, slideMaxSeconds: 1.20f,
            speedCapFactor: 0.96f, propImpactNoiseFactor: 1.4f, priority: 1);

        public static readonly SurfaceProfile OilSlick = new SurfaceProfile(
            SurfaceKind.OilSlick,
            crouchNoise: 0.05f, walkNoise: 0.09f, runNoise: 0.30f, loudNoise: 1.00f,
            tractionFactor: 0.30f, slideFrictionFactor: 0.35f, slideMaxSeconds: 1.60f,
            speedCapFactor: 1.00f, propImpactNoiseFactor: 0.8f, priority: 3);

        public static readonly SurfaceProfile MetalGrating = new SurfaceProfile(
            SurfaceKind.MetalGrating,
            crouchNoise: 0.12f, walkNoise: 0.25f, runNoise: 0.70f, loudNoise: 1.00f,
            tractionFactor: 1.05f, slideFrictionFactor: 1.15f, slideMaxSeconds: 1.20f,
            speedCapFactor: 1.00f, propImpactNoiseFactor: 1.3f, priority: 4);

        public static SurfaceProfile For(SurfaceKind kind)
        {
            switch (kind)
            {
                case SurfaceKind.Water:
                    return Water;
                case SurfaceKind.Gravel:
                    return Gravel;
                case SurfaceKind.OilSlick:
                    return OilSlick;
                case SurfaceKind.MetalGrating:
                    return MetalGrating;
                default:
                    return Concrete;
            }
        }
    }

    public enum SurfaceZoneShape
    {
        Circle = 0,
        OrientedBox = 1
    }

    /// <summary>
    /// A floor surface patch defined in room-local space so it stays aligned across B-029 moving-room reconfigurations.
    /// </summary>
    public readonly struct FloorSurfaceZone
    {
        public readonly SurfaceKind Kind;
        public readonly SurfaceZoneShape Shape;
        public readonly float LocalX;
        public readonly float LocalZ;
        public readonly float YawDegrees;
        public readonly float HalfLength;
        public readonly float HalfWidth;
        public readonly float MinHeight;
        public readonly float MaxHeight;
        public readonly int Priority;

        public FloorSurfaceZone(
            SurfaceKind kind,
            SurfaceZoneShape shape,
            float localX,
            float localZ,
            float yawDegrees,
            float halfLength,
            float halfWidth,
            float minHeight = -0.10f,
            float maxHeight = 0.35f,
            int priority = -1)
        {
            Kind = kind;
            Shape = shape;
            LocalX = localX;
            LocalZ = localZ;
            YawDegrees = yawDegrees;
            HalfLength = halfLength;
            HalfWidth = halfWidth;
            MinHeight = minHeight;
            MaxHeight = maxHeight;
            Priority = priority >= 0 ? priority : SurfaceCatalog.For(kind).Priority;
        }

        public static FloorSurfaceZone Circle(
            SurfaceKind kind,
            float localX,
            float localZ,
            float radius,
            float minHeight = -0.10f,
            float maxHeight = 0.35f)
        {
            return new FloorSurfaceZone(
                kind, SurfaceZoneShape.Circle,
                localX, localZ, 0f,
                radius, radius,
                minHeight, maxHeight);
        }

        public static FloorSurfaceZone OrientedBox(
            SurfaceKind kind,
            float localX,
            float localZ,
            float yawDegrees,
            float halfLength,
            float halfWidth,
            float minHeight = -0.10f,
            float maxHeight = 0.35f)
        {
            return new FloorSurfaceZone(
                kind, SurfaceZoneShape.OrientedBox,
                localX, localZ, yawDegrees,
                halfLength, halfWidth,
                minHeight, maxHeight);
        }

        public FloorSurfaceZone RotatedBySteps(int rotationStep)
        {
            int steps = ((rotationStep % 6) + 6) % 6;
            if (steps == 0)
            {
                return this;
            }

            float angleDeg = steps * 60f;
            float rad = angleDeg * (float)(Math.PI / 180.0);
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);
            float rx = LocalX * cos + LocalZ * sin;
            float rz = -LocalX * sin + LocalZ * cos;
            return new FloorSurfaceZone(
                Kind, Shape, rx, rz, YawDegrees + angleDeg,
                HalfLength, HalfWidth, MinHeight, MaxHeight, Priority);
        }

        public bool Contains(float localX, float localZ, float localY)
        {
            if (localY < MinHeight || localY > MaxHeight)
            {
                return false;
            }

            float dx = localX - LocalX;
            float dz = localZ - LocalZ;
            if (Shape == SurfaceZoneShape.Circle)
            {
                return dx * dx + dz * dz <= HalfLength * HalfLength;
            }

            // Unity Y-rotation: local +X is (cos, -sin), local +Z is (sin, cos).
            float rad = YawDegrees * (float)(Math.PI / 180.0);
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);
            float projX = dx * cos - dz * sin;
            float projZ = dx * sin + dz * cos;
            return Math.Abs(projX) <= HalfLength && Math.Abs(projZ) <= HalfWidth;
        }
    }

    /// <summary>
    /// Pure-logic per-room surface lookup table.
    /// </summary>
    public sealed class FloorSurfaceMap
    {
        private readonly List<FloorSurfaceZone> zones = new List<FloorSurfaceZone>();

        public IReadOnlyList<FloorSurfaceZone> Zones => zones;

        public void Add(FloorSurfaceZone zone) => zones.Add(zone);

        public void Clear() => zones.Clear();

        public SurfaceKind Sample(float localX, float localZ, float localY = 0f)
        {
            SurfaceKind best = SurfaceKind.Concrete;
            int bestPriority = -1;
            for (int i = 0; i < zones.Count; i++)
            {
                FloorSurfaceZone z = zones[i];
                if (z.Priority > bestPriority && z.Contains(localX, localZ, localY))
                {
                    best = z.Kind;
                    bestPriority = z.Priority;
                }
            }

            return best;
        }
    }

    public sealed class RoomSurfacePreset
    {
        public string Id { get; }
        public IReadOnlyList<FloorSurfaceZone> Zones { get; }

        public RoomSurfacePreset(string id, IReadOnlyList<FloorSurfaceZone> zones)
        {
            Id = id;
            Zones = zones ?? Array.Empty<FloorSurfaceZone>();
        }

        public static readonly RoomSurfacePreset WaterLeakPatch = new RoomSurfacePreset(
            "WaterLeakPatch",
            new[]
            {
                FloorSurfaceZone.Circle(SurfaceKind.Water, -0.80f, 0.50f, 2.30f),
                FloorSurfaceZone.Circle(SurfaceKind.Water, 1.40f, -0.90f, 1.40f)
            });

        public static readonly RoomSurfacePreset GravelStrip = new RoomSurfacePreset(
            "GravelStrip",
            new[]
            {
                FloorSurfaceZone.OrientedBox(SurfaceKind.Gravel, 0f, 0.40f, 30f, 2.80f, 1.35f)
            });

        public static readonly RoomSurfacePreset OilSlickCorridor = new RoomSurfacePreset(
            "OilSlickCorridor",
            new[]
            {
                FloorSurfaceZone.OrientedBox(SurfaceKind.OilSlick, 0.20f, -0.20f, 0f, 2.40f, 1.15f),
                FloorSurfaceZone.Circle(SurfaceKind.OilSlick, -1.90f, 0.40f, 1.25f)
            });

        public static readonly RoomSurfacePreset MetalGratingWalkway = new RoomSurfacePreset(
            "MetalGratingWalkway",
            new[]
            {
                FloorSurfaceZone.OrientedBox(SurfaceKind.MetalGrating, 0f, 0f, 60f, 3.00f, 0.95f)
            });

        public static readonly IReadOnlyList<RoomSurfacePreset> AllPresets = new[]
        {
            WaterLeakPatch,
            GravelStrip,
            OilSlickCorridor,
            MetalGratingWalkway
        };
    }

    public readonly struct PlannedFloorSurface
    {
        public readonly RoomId Room;
        public readonly RoomSurfacePreset Preset;
        public readonly int RotationStep;

        public PlannedFloorSurface(RoomId room, RoomSurfacePreset preset, int rotationStep)
        {
            Room = room;
            Preset = preset;
            RotationStep = ((rotationStep % 6) + 6) % 6;
        }
    }

    public static class FloorSurfacePlanner
    {
        public const float DefaultFillRatio = 0.55f;

        public static List<PlannedFloorSurface> Plan(
            IMapLayout layout,
            IReadOnlyCollection<RoomId> keepEmpty,
            IRandom rng,
            float fillRatio = DefaultFillRatio)
        {
            var result = new List<PlannedFloorSurface>();
            if (layout == null || rng == null || fillRatio <= 0f || RoomSurfacePreset.AllPresets.Count == 0)
            {
                return result;
            }

            var ordered = new List<RoomId>(layout.Rooms);
            ordered.Sort((a, b) =>
            {
                int qCmp = a.Q.CompareTo(b.Q);
                return qCmp != 0 ? qCmp : a.R.CompareTo(b.R);
            });

            HashSet<RoomId> reserved = keepEmpty != null ? new HashSet<RoomId>(keepEmpty) : new HashSet<RoomId>();

            for (int i = 0; i < ordered.Count; i++)
            {
                RoomId room = ordered[i];
                if (reserved.Contains(room))
                {
                    continue;
                }

                if (rng.NextFloat() >= fillRatio)
                {
                    continue;
                }

                RoomSurfacePreset preset = RoomSurfacePreset.AllPresets[rng.NextInt(RoomSurfacePreset.AllPresets.Count)];
                int step = rng.NextInt(6);
                result.Add(new PlannedFloorSurface(room, preset, step));
            }

            return result;
        }
    }
}
