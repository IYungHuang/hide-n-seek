using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// Categories of permanent in-room interior structures (Plan A, 2026-12-11).
    /// All structures are defined in room-local space so they travel and rotate with B-029 moving rooms.
    /// </summary>
    public enum InteriorStructureKind
    {
        HalfPartition,
        TallPartition,
        WireMesh,
        Pillar,
        InspectionPlatform,
        HalfShutterWall,
        ServiceWindowWall
    }

    /// <summary>
    /// One immutable geometric block of an interior structure in room-local coordinates.
    /// Yaw follows Unity's Y-axis clockwise convention: local +X rotates to (cos(yaw), -sin(yaw)),
    /// local +Z rotates to (sin(yaw), cos(yaw)).
    /// </summary>
    public readonly struct InteriorBlockSpec
    {
        public const float RoomWallHeight = 4.0f;
        public const float HalfPartitionHeight = 1.10f;
        public const float HalfPartitionThickness = 0.50f;
        public const float TallPartitionHeight = 2.60f;
        public const float TallPartitionThickness = 0.30f;
        public const float WireMeshKickplateHeight = 0.35f;
        public const float WireMeshHeight = 2.50f;
        public const float WireMeshThickness = 0.12f;
        public const float DefaultPillarRadius = 0.70f;

        public readonly InteriorStructureKind Kind;
        public readonly float LocalX;
        public readonly float LocalZ;
        public readonly float YawDegrees;
        public readonly float HalfLength;
        public readonly float HalfWidth;
        public readonly float Bottom;
        public readonly float Top;
        public readonly bool BlocksMovement;
        public readonly bool BlocksSight;
        public readonly bool BlocksGrab;
        public readonly bool ClimbableTop;
        public readonly bool WalkableRamp;

        public InteriorBlockSpec(
            InteriorStructureKind kind,
            float localX,
            float localZ,
            float yawDegrees,
            float halfLength,
            float halfWidth,
            float bottom,
            float top,
            bool blocksMovement,
            bool blocksSight,
            bool blocksGrab,
            bool climbableTop = false,
            bool walkableRamp = false)
        {
            Kind = kind;
            LocalX = localX;
            LocalZ = localZ;
            YawDegrees = yawDegrees;
            HalfLength = halfLength;
            HalfWidth = halfWidth;
            Bottom = bottom;
            Top = top;
            BlocksMovement = blocksMovement;
            BlocksSight = blocksSight;
            BlocksGrab = blocksGrab;
            ClimbableTop = climbableTop;
            WalkableRamp = walkableRamp;
        }

        /// <summary>A-1 half-height climbable partition / console (1.10 m tall, 0.50 m thick).</summary>
        public static InteriorBlockSpec HalfPartition(float localX, float localZ, float yawDegrees, float length)
        {
            return new InteriorBlockSpec(
                InteriorStructureKind.HalfPartition,
                localX, localZ, yawDegrees,
                length * 0.5f, HalfPartitionThickness * 0.5f,
                0f, HalfPartitionHeight,
                blocksMovement: true, blocksSight: true, blocksGrab: true, climbableTop: true);
        }

        /// <summary>A-1 tall sightline partition (2.60 m tall, 0.30 m thick; 1.40 m overhead gap for throws and future vents).</summary>
        public static InteriorBlockSpec TallPartition(float localX, float localZ, float yawDegrees, float length)
        {
            return new InteriorBlockSpec(
                InteriorStructureKind.TallPartition,
                localX, localZ, yawDegrees,
                length * 0.5f, TallPartitionThickness * 0.5f,
                0f, TallPartitionHeight,
                blocksMovement: true, blocksSight: true, blocksGrab: true);
        }

        /// <summary>
        /// A-2 see-through wire mesh barrier: solid 0.35 m kickplate at the base plus see-through mesh up to 2.50 m.
        /// Sight and flashlight pass through the upper mesh; movement and grabs are blocked by both.
        /// </summary>
        public static InteriorBlockSpec[] WireMesh(float localX, float localZ, float yawDegrees, float length)
        {
            float halfLen = length * 0.5f;
            float halfThick = WireMeshThickness * 0.5f;
            return new[]
            {
                new InteriorBlockSpec(
                    InteriorStructureKind.WireMesh,
                    localX, localZ, yawDegrees,
                    halfLen, halfThick,
                    0f, WireMeshKickplateHeight,
                    blocksMovement: true, blocksSight: true, blocksGrab: true),
                new InteriorBlockSpec(
                    InteriorStructureKind.WireMesh,
                    localX, localZ, yawDegrees,
                    halfLen, halfThick,
                    WireMeshKickplateHeight, WireMeshHeight,
                    blocksMovement: true, blocksSight: false, blocksGrab: true)
            };
        }

        /// <summary>A-3 floor-to-ceiling structural pillar or pipe cluster.</summary>
        public static InteriorBlockSpec Pillar(float localX, float localZ, float radius = DefaultPillarRadius)
        {
            return new InteriorBlockSpec(
                InteriorStructureKind.Pillar,
                localX, localZ, 0f,
                radius, radius,
                0f, RoomWallHeight,
                blocksMovement: true, blocksSight: true, blocksGrab: true);
        }

        /// <summary>
        /// Transforms this local block into a world-space <see cref="WallBlock"/> for a room at
        /// (<paramref name="roomCenterX"/>, <paramref name="roomCenterZ"/>) turned by <paramref name="roomYawDegrees"/>.
        /// </summary>
        public WallBlock ToWorldWallBlock(float roomCenterX, float roomCenterZ, float roomYawDegrees)
        {
            float roomRad = roomYawDegrees * (float)(Math.PI / 180.0);
            float rCos = (float)Math.Cos(roomRad);
            float rSin = (float)Math.Sin(roomRad);

            // Unity Y-rotation: x' = x * cos + z * sin, z' = -x * sin + z * cos
            float worldX = roomCenterX + LocalX * rCos + LocalZ * rSin;
            float worldZ = roomCenterZ - LocalX * rSin + LocalZ * rCos;

            float totalRad = (roomYawDegrees + YawDegrees) * (float)(Math.PI / 180.0);
            float axisX = (float)Math.Cos(totalRad);
            float axisZ = -(float)Math.Sin(totalRad);

            var block = new WallBlock(worldX, worldZ, axisX, axisZ, HalfLength, HalfWidth, Bottom, Top);
            block.KeptInLanes = true;
            return block;
        }
    }

    /// <summary>
    /// A reusable, geometry-validated interior layout preset for one hex room.
    /// Reports occupied outer corners (0..5) so <see cref="PropPlanner"/> avoids overlapping fixed structures.
    /// </summary>
    public sealed class RoomStructurePreset
    {
        public string Id { get; }
        public IReadOnlyList<InteriorBlockSpec> Blocks { get; }
        public IReadOnlyList<int> OccupiedCorners { get; }

        public RoomStructurePreset(string id, IReadOnlyList<InteriorBlockSpec> blocks, IReadOnlyList<int> occupiedCorners = null)
        {
            Id = id;
            Blocks = blocks ?? Array.Empty<InteriorBlockSpec>();
            OccupiedCorners = occupiedCorners ?? Array.Empty<int>();
        }

        public static readonly RoomStructurePreset Empty = new RoomStructurePreset("Empty", Array.Empty<InteriorBlockSpec>());

        /// <summary>Two symmetric A-3 pillars framing a figure-eight looping core.</summary>
        public static readonly RoomStructurePreset CentralTwinPillars = new RoomStructurePreset(
            "CentralTwinPillars",
            new[]
            {
                InteriorBlockSpec.Pillar(-1.90f, 0f, 0.65f),
                InteriorBlockSpec.Pillar(1.90f, 0f, 0.65f)
            });

        /// <summary>Off-centre A-2 see-through wire mesh paired with an opposing A-1 climbable half partition.</summary>
        public static readonly RoomStructurePreset DiagonalWireMeshAndCover = CreateDiagonalWireMeshAndCover();

        /// <summary>Off-centre A-1 tall sightline partition paired with a perpendicular A-1 climbable half partition.</summary>
        public static readonly RoomStructurePreset CentralTallPartition = new RoomStructurePreset(
            "CentralTallPartition",
            new[]
            {
                InteriorBlockSpec.TallPartition(-1.25f, 0.90f, 30f, 2.60f),
                InteriorBlockSpec.HalfPartition(1.75f, -1.00f, 120f, 2.20f)
            });

        /// <summary>Single off-centre A-3 pillar paired with an A-2 wire mesh screen.</summary>
        public static readonly RoomStructurePreset PillarAndWireMesh = CreatePillarAndWireMesh();

        /// <summary>All Phase A1 presets (A-1 partitions, A-2 wire mesh, A-3 pillars).</summary>
        public static readonly IReadOnlyList<RoomStructurePreset> PhaseA1Presets = new[]
        {
            Empty,
            CentralTwinPillars,
            DiagonalWireMeshAndCover,
            CentralTallPartition,
            PillarAndWireMesh
        };

        private static RoomStructurePreset CreateDiagonalWireMeshAndCover()
        {
            var list = new List<InteriorBlockSpec>();
            list.AddRange(InteriorBlockSpec.WireMesh(-1.10f, 1.00f, 30f, 2.80f));
            list.Add(InteriorBlockSpec.HalfPartition(1.70f, -1.10f, -30f, 2.20f));
            return new RoomStructurePreset("DiagonalWireMeshAndCover", list);
        }

        private static RoomStructurePreset CreatePillarAndWireMesh()
        {
            var list = new List<InteriorBlockSpec>();
            list.Add(InteriorBlockSpec.Pillar(-1.85f, -0.55f, 0.65f));
            list.AddRange(InteriorBlockSpec.WireMesh(1.35f, 0.75f, 60f, 2.60f));
            return new RoomStructurePreset("PillarAndWireMesh", list);
        }
    }
}
