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
        public const float PlatformHeight = 0.75f;
        public const float PlatformEdgeThickness = 0.08f;
        public const float ShutterOpeningHeight = 1.20f;
        public const float ShutterWallHeight = 2.60f;
        public const float ShutterWallThickness = 0.30f;
        public const float WindowSillHeight = 0.95f;
        public const float WindowTopHeight = 2.15f;
        public const float WindowWallHeight = 2.60f;
        public const float WindowWallThickness = 0.30f;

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
        /// A-4 raised inspection platform (0.75 m tall) with a single wide ramp on its local -X side and
        /// nav-only vertical drop-off edges on the other three sides so onis must route via the ramp
        /// while the player can climb up or drop off from any side.
        /// </summary>
        public static InteriorBlockSpec[] InspectionPlatform(
            float localX,
            float localZ,
            float yawDegrees,
            float deckLength = 2.40f,
            float deckWidth = 1.90f,
            float rampLength = 2.00f,
            float rampWidth = 1.70f)
        {
            float halfDeckLen = deckLength * 0.5f;
            float halfDeckWid = deckWidth * 0.5f;
            float halfRampLen = rampLength * 0.5f;
            float halfRampWid = rampWidth * 0.5f;
            float halfEdge = PlatformEdgeThickness * 0.5f;

            var list = new List<InteriorBlockSpec>(5)
            {
                // Solid deck (walkable in nav grid; climbable from sides)
                new InteriorBlockSpec(
                    InteriorStructureKind.InspectionPlatform,
                    localX, localZ, yawDegrees,
                    halfDeckLen, halfDeckWid,
                    0f, PlatformHeight,
                    blocksMovement: false, blocksSight: true, blocksGrab: true, climbableTop: true, walkableRamp: false)
            };

            // Ramp attached to local -X side
            OffsetLocal(localX, localZ, yawDegrees, -(halfDeckLen + halfRampLen), 0f, out float rx, out float rz);
            list.Add(new InteriorBlockSpec(
                InteriorStructureKind.InspectionPlatform,
                rx, rz, yawDegrees,
                halfRampLen, halfRampWid,
                0f, PlatformHeight,
                blocksMovement: false, blocksSight: true, blocksGrab: true, climbableTop: false, walkableRamp: true));

            // Three nav-only drop-off borders (+X, +Z, -Z) so onis cannot step straight up/down vertical faces
            OffsetLocal(localX, localZ, yawDegrees, halfDeckLen + halfEdge, 0f, out float px, out float pz);
            list.Add(new InteriorBlockSpec(
                InteriorStructureKind.InspectionPlatform,
                px, pz, yawDegrees,
                halfEdge, halfDeckWid,
                0f, PlatformHeight,
                blocksMovement: true, blocksSight: false, blocksGrab: false));

            OffsetLocal(localX, localZ, yawDegrees, 0f, halfDeckWid + halfEdge, out float pzx, out float pzz);
            list.Add(new InteriorBlockSpec(
                InteriorStructureKind.InspectionPlatform,
                pzx, pzz, yawDegrees,
                halfDeckLen, halfEdge,
                0f, PlatformHeight,
                blocksMovement: true, blocksSight: false, blocksGrab: false));

            OffsetLocal(localX, localZ, yawDegrees, 0f, -(halfDeckWid + halfEdge), out float nzx, out float nzz);
            list.Add(new InteriorBlockSpec(
                InteriorStructureKind.InspectionPlatform,
                nzx, nzz, yawDegrees,
                halfDeckLen, halfEdge,
                0f, PlatformHeight,
                blocksMovement: true, blocksSight: false, blocksGrab: false));

            return list.ToArray();
        }

        /// <summary>
        /// A-5a partition wall with a central half-open shutter (1.20 m overhead clearance):
        /// Player, Stalker and Standard can crouch/slide underneath; Breaker is blocked.
        /// </summary>
        public static InteriorBlockSpec[] HalfShutterWall(
            float localX,
            float localZ,
            float yawDegrees,
            float totalLength = 3.20f,
            float openingWidth = 1.80f)
        {
            float halfThick = ShutterWallThickness * 0.5f;
            float sideLen = Math.Max(0.25f, (totalLength - openingWidth) * 0.5f);
            float sideHalf = sideLen * 0.5f;
            float sideOffset = openingWidth * 0.5f + sideHalf;

            OffsetLocal(localX, localZ, yawDegrees, -sideOffset, 0f, out float lx, out float lz);
            OffsetLocal(localX, localZ, yawDegrees, sideOffset, 0f, out float rx, out float rz);

            return new[]
            {
                new InteriorBlockSpec(
                    InteriorStructureKind.HalfShutterWall,
                    lx, lz, yawDegrees,
                    sideHalf, halfThick,
                    0f, ShutterWallHeight,
                    blocksMovement: true, blocksSight: true, blocksGrab: true),
                new InteriorBlockSpec(
                    InteriorStructureKind.HalfShutterWall,
                    rx, rz, yawDegrees,
                    sideHalf, halfThick,
                    0f, ShutterWallHeight,
                    blocksMovement: true, blocksSight: true, blocksGrab: true),
                new InteriorBlockSpec(
                    InteriorStructureKind.HalfShutterWall,
                    localX, localZ, yawDegrees,
                    openingWidth * 0.5f, halfThick,
                    ShutterOpeningHeight, ShutterWallHeight,
                    blocksMovement: true, blocksSight: true, blocksGrab: true)
            };
        }

        /// <summary>
        /// A-5b partition wall with a central pass-through service window (0.95 m sill, 2.15 m lintel):
        /// see-through and throw-through; player can crouch under the sill or climb over; onis must go around.
        /// </summary>
        public static InteriorBlockSpec[] ServiceWindowWall(
            float localX,
            float localZ,
            float yawDegrees,
            float totalLength = 2.80f,
            float openingWidth = 1.20f)
        {
            float halfThick = WindowWallThickness * 0.5f;
            float sideLen = Math.Max(0.25f, (totalLength - openingWidth) * 0.5f);
            float sideHalf = sideLen * 0.5f;
            float sideOffset = openingWidth * 0.5f + sideHalf;

            OffsetLocal(localX, localZ, yawDegrees, -sideOffset, 0f, out float lx, out float lz);
            OffsetLocal(localX, localZ, yawDegrees, sideOffset, 0f, out float rx, out float rz);

            return new[]
            {
                new InteriorBlockSpec(
                    InteriorStructureKind.ServiceWindowWall,
                    lx, lz, yawDegrees,
                    sideHalf, halfThick,
                    0f, WindowWallHeight,
                    blocksMovement: true, blocksSight: true, blocksGrab: true),
                new InteriorBlockSpec(
                    InteriorStructureKind.ServiceWindowWall,
                    rx, rz, yawDegrees,
                    sideHalf, halfThick,
                    0f, WindowWallHeight,
                    blocksMovement: true, blocksSight: true, blocksGrab: true),
                new InteriorBlockSpec(
                    InteriorStructureKind.ServiceWindowWall,
                    localX, localZ, yawDegrees,
                    openingWidth * 0.5f, halfThick,
                    0f, WindowSillHeight,
                    blocksMovement: true, blocksSight: true, blocksGrab: true, climbableTop: true),
                new InteriorBlockSpec(
                    InteriorStructureKind.ServiceWindowWall,
                    localX, localZ, yawDegrees,
                    openingWidth * 0.5f, halfThick,
                    WindowTopHeight, WindowWallHeight,
                    blocksMovement: true, blocksSight: true, blocksGrab: true)
            };
        }

        private static void OffsetLocal(
            float originX,
            float originZ,
            float yawDegrees,
            float dx,
            float dz,
            out float outX,
            out float outZ)
        {
            float rad = yawDegrees * (float)(Math.PI / 180.0);
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);
            outX = originX + dx * cos + dz * sin;
            outZ = originZ - dx * sin + dz * cos;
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
            OccupiedCorners = occupiedCorners ?? ComputeOccupiedCorners(Blocks);
        }

        /// <summary>
        /// Computes which of the 6 outer hex corners (30 + 60k degrees at <paramref name="spotRadius"/>)
        /// fall within <paramref name="clearanceRadius"/> of any solid block in <paramref name="blocks"/>.
        /// </summary>
        public static IReadOnlyList<int> ComputeOccupiedCorners(
            IReadOnlyList<InteriorBlockSpec> blocks,
            float spotRadius = PropPlanner.DefaultSpotRadius,
            float clearanceRadius = 0.90f)
        {
            if (blocks == null || blocks.Count == 0)
            {
                return Array.Empty<int>();
            }

            List<int> occupied = null;
            for (int corner = 0; corner < 6; corner++)
            {
                double rad = (30.0 + 60.0 * corner) * (Math.PI / 180.0);
                float cx = (float)(Math.Cos(rad) * spotRadius);
                float cz = (float)(Math.Sin(rad) * spotRadius);

                for (int i = 0; i < blocks.Count; i++)
                {
                    InteriorBlockSpec spec = blocks[i];
                    if (spec.Top <= 0f)
                    {
                        continue;
                    }

                    WallBlock wb = spec.ToWorldWallBlock(0f, 0f, 0f);
                    if (wb.DistanceTo(cx, cz) < clearanceRadius)
                    {
                        if (occupied == null)
                        {
                            occupied = new List<int>(6);
                        }
                        occupied.Add(corner);
                        break;
                    }
                }
            }

            return occupied != null ? (IReadOnlyList<int>)occupied.ToArray() : Array.Empty<int>();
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

        /// <summary>A-4 raised inspection platform with single wide ramp and vertical drop-off edges.</summary>
        public static readonly RoomStructurePreset OffsetInspectionPlatform = new RoomStructurePreset(
            "OffsetInspectionPlatform",
            InteriorBlockSpec.InspectionPlatform(0.60f, 0f, 30f));

        /// <summary>A-5a central half-open shutter partition (crouch/slide pass-through, blocks Breaker).</summary>
        public static readonly RoomStructurePreset HalfShutterPartition = new RoomStructurePreset(
            "HalfShutterPartition",
            InteriorBlockSpec.HalfShutterWall(0f, 0f, 30f));

        /// <summary>A-5b central service window partition (see-through, climbable sill, blocks all onis).</summary>
        public static readonly RoomStructurePreset ServiceWindowPartition = new RoomStructurePreset(
            "ServiceWindowPartition",
            InteriorBlockSpec.ServiceWindowWall(0f, 0f, -30f));

        /// <summary>All Phase A1 presets (A-1 partitions, A-2 wire mesh, A-3 pillars).</summary>
        public static readonly IReadOnlyList<RoomStructurePreset> PhaseA1Presets = new[]
        {
            Empty,
            CentralTwinPillars,
            DiagonalWireMeshAndCover,
            CentralTallPartition,
            PillarAndWireMesh
        };

        /// <summary>All Phase A2 presets (A-4 inspection platform, A-5a half-shutter, A-5b service window).</summary>
        public static readonly IReadOnlyList<RoomStructurePreset> PhaseA2Presets = new[]
        {
            OffsetInspectionPlatform,
            HalfShutterPartition,
            ServiceWindowPartition
        };

        /// <summary>Combined Phase A1 + Phase A2 presets.</summary>
        public static readonly IReadOnlyList<RoomStructurePreset> AllPresets = new[]
        {
            Empty,
            CentralTwinPillars,
            DiagonalWireMeshAndCover,
            CentralTallPartition,
            PillarAndWireMesh,
            OffsetInspectionPlatform,
            HalfShutterPartition,
            ServiceWindowPartition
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

    /// <summary>One room's planned Plan A interior structure preset and rotation step.</summary>
    public readonly struct PlannedInteriorStructure
    {
        public readonly RoomId Room;
        public readonly RoomStructurePreset Preset;
        public readonly int RotationStep;
        public readonly IReadOnlyList<int> OccupiedCorners;

        public PlannedInteriorStructure(
            RoomId room,
            RoomStructurePreset preset,
            int rotationStep,
            IReadOnlyList<int> occupiedCorners)
        {
            Room = room;
            Preset = preset;
            RotationStep = ((rotationStep % 6) + 6) % 6;
            OccupiedCorners = occupiedCorners ?? Array.Empty<int>();
        }
    }

    /// <summary>
    /// Deterministic planner that assigns validated <see cref="RoomStructurePreset"/> layouts to non-reserved
    /// hex rooms and transforms their occupied corners so <see cref="PropPlanner"/> avoids overlapping them.
    /// </summary>
    public static class InteriorStructurePlanner
    {
        public const float DefaultFillRatio = 0.65f;

        public static List<PlannedInteriorStructure> Plan(
            IMapLayout layout,
            IReadOnlyCollection<RoomId> keepEmpty,
            IRandom rng,
            float fillRatio = DefaultFillRatio)
        {
            var result = new List<PlannedInteriorStructure>();
            if (layout == null || rng == null || fillRatio <= 0f)
            {
                return result;
            }

            var nonEmptyPresets = new List<RoomStructurePreset>();
            for (int i = 0; i < RoomStructurePreset.AllPresets.Count; i++)
            {
                RoomStructurePreset p = RoomStructurePreset.AllPresets[i];
                if (p != null && p.Blocks != null && p.Blocks.Count > 0)
                {
                    nonEmptyPresets.Add(p);
                }
            }

            if (nonEmptyPresets.Count == 0)
            {
                return result;
            }

            var orderedRooms = new List<RoomId>(layout.Rooms);
            orderedRooms.Sort((a, b) =>
            {
                int qCmp = a.Q.CompareTo(b.Q);
                return qCmp != 0 ? qCmp : a.R.CompareTo(b.R);
            });

            HashSet<RoomId> reserved = keepEmpty != null ? new HashSet<RoomId>(keepEmpty) : new HashSet<RoomId>();

            for (int i = 0; i < orderedRooms.Count; i++)
            {
                RoomId room = orderedRooms[i];
                if (reserved.Contains(room))
                {
                    continue;
                }

                if (rng.NextFloat() >= fillRatio)
                {
                    continue;
                }

                RoomStructurePreset preset = nonEmptyPresets[rng.NextInt(nonEmptyPresets.Count)];
                int rotationStep = rng.NextInt(6);

                IReadOnlyList<int> baseCorners = preset.OccupiedCorners;
                int[] rotatedCorners;
                if (baseCorners == null || baseCorners.Count == 0)
                {
                    rotatedCorners = Array.Empty<int>();
                }
                else
                {
                    rotatedCorners = new int[baseCorners.Count];
                    for (int c = 0; c < baseCorners.Count; c++)
                    {
                        rotatedCorners[c] = ((baseCorners[c] + rotationStep) % 6 + 6) % 6;
                    }
                }

                result.Add(new PlannedInteriorStructure(room, preset, rotationStep, rotatedCorners));
            }

            return result;
        }

        public static IEnumerable<(RoomId Room, int Corner)> TakenCorners(IEnumerable<PlannedInteriorStructure> planned)
        {
            if (planned == null)
            {
                yield break;
            }

            foreach (PlannedInteriorStructure item in planned)
            {
                if (item.OccupiedCorners == null)
                {
                    continue;
                }

                for (int i = 0; i < item.OccupiedCorners.Count; i++)
                {
                    yield return (item.Room, item.OccupiedCorners[i]);
                }
            }
        }
    }
}
