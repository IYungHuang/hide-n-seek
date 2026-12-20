using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    public readonly struct InteriorValidationResult
    {
        public readonly bool IsValid;
        public readonly string FailureReason;

        public InteriorValidationResult(bool isValid, string failureReason = null)
        {
            IsValid = isValid;
            FailureReason = failureReason;
        }

        public static InteriorValidationResult Ok() => new InteriorValidationResult(true);
        public static InteriorValidationResult Fail(string reason) => new InteriorValidationResult(false, reason);
    }

    /// <summary>
    /// Pure-logic validator ensuring any room's interior structures preserve six-edge doorway clearance,
    /// widest-oni (Breaker) main-region connectivity, and B-029 room-rotation invariance.
    /// </summary>
    public static class InteriorPlacementValidator
    {
        public const float WallMargin = 0.35f;
        public const float DefaultDoorHalfOpening = 0.90f;
        public const float TowerClearanceMargin = 0.10f;
        public const float OuterWallThickness = 0.30f;

        /// <summary>Validates <paramref name="blocks"/> across all 6 possible 60-degree B-029 room rotations.</summary>
        public static InteriorValidationResult ValidateAllRotations(
            IReadOnlyList<InteriorBlockSpec> blocks,
            float roomRadius = HexGeometry.Radius)
        {
            for (int step = 0; step < 6; step++)
            {
                float yaw = step * 60f;
                InteriorValidationResult res = ValidateRoom(blocks, yaw, roomRadius);
                if (!res.IsValid)
                {
                    return InteriorValidationResult.Fail($"Rotation {yaw:0}deg failed: {res.FailureReason}");
                }
            }

            return InteriorValidationResult.Ok();
        }

        /// <summary>
        /// Validates <paramref name="blocks"/> at a specific <paramref name="roomYawDegrees"/> with all 6 edges
        /// treated as active doorways (<c>everyEdge = true</c>) for the widest oni (<see cref="DoorwayClearance.WidestOni"/>).
        /// </summary>
        public static InteriorValidationResult ValidateRoom(
            IReadOnlyList<InteriorBlockSpec> blocks,
            float roomYawDegrees = 0f,
            float roomRadius = HexGeometry.Radius)
        {
            if (blocks == null || blocks.Count == 0)
            {
                return InteriorValidationResult.Ok();
            }

            float maxInradius = roomRadius * (float)Math.Sqrt(3.0) * 0.5f - WallMargin;
            BodySpec widest = DoorwayClearance.WidestOni();
            float widestHalf = widest.ClearanceRadius(0f, widest.Height);
            float approach = DoorwayClearance.Approach(DefaultDoorHalfOpening, widestHalf);
            float laneHalf = Math.Max(DoorwayClearance.Lane(DefaultDoorHalfOpening, widestHalf), 0.15f);

            var walls = new List<WallBlock>(12 + blocks.Count);
            var lanes = new List<WallBlock>(6);
            var edgeMids = new (float X, float Z, float OutX, float OutZ)[6];

            float apothem = roomRadius * (float)Math.Sqrt(3.0) * 0.5f;
            float sideHalf = roomRadius * 0.5f;

            for (int e = 0; e < 6; e++)
            {
                float angleRad = (60f + 60f * e) * (float)(Math.PI / 180.0);
                float outX = (float)Math.Cos(angleRad);
                float outZ = (float)Math.Sin(angleRad);
                float midX = outX * apothem;
                float midZ = outZ * apothem;
                edgeMids[e] = (midX, midZ, outX, outZ);

                // Outer hex wall segment (two posts flanking the doorway opening)
                float tanX = -outZ;
                float tanZ = outX;
                float postHalf = Math.Max(0.1f, (sideHalf - DefaultDoorHalfOpening) * 0.5f);
                float postOffset = DefaultDoorHalfOpening + postHalf;
                walls.Add(new WallBlock(midX + tanX * postOffset, midZ + tanZ * postOffset, tanX, tanZ, postHalf, OuterWallThickness * 0.5f));
                walls.Add(new WallBlock(midX - tanX * postOffset, midZ - tanZ * postOffset, tanX, tanZ, postHalf, OuterWallThickness * 0.5f));

                lanes.Add(new WallBlock(midX, midZ, outX, outZ, approach + DoorwayClearance.FurtherBack, laneHalf));
            }

            for (int i = 0; i < blocks.Count; i++)
            {
                InteriorBlockSpec spec = blocks[i];
                if (spec.Bottom < 0f || spec.Top <= spec.Bottom || spec.Top > InteriorBlockSpec.RoomWallHeight + 1e-4f)
                {
                    return InteriorValidationResult.Fail($"Block {i} ({spec.Kind}) has invalid vertical bounds [{spec.Bottom}, {spec.Top}].");
                }

                if (spec.HalfLength <= 0f || spec.HalfWidth <= 0f)
                {
                    return InteriorValidationResult.Fail($"Block {i} ({spec.Kind}) has non-positive footprint.");
                }

                WallBlock wb = spec.ToWorldWallBlock(0f, 0f, roomYawDegrees);

                // Ensure all 4 footprint corners stay safely inside the hex room apothem.
                if (!CornersInsideHex(wb, maxInradius))
                {
                    return InteriorValidationResult.Fail($"Block {i} ({spec.Kind}) extends outside hex interior margin.");
                }

                if (!spec.BlocksMovement || spec.WalkableRamp)
                {
                    continue;
                }

                // Check direct doorway axis clearance against all 6 edges (same rule as GrayboxBootstrap.ClearOfTheWaysIn).
                float requiredGap = widestHalf + TowerClearanceMargin;
                for (int e = 0; e < 6; e++)
                {
                    var edge = edgeMids[e];
                    float gap = AxisGap(wb, edge.X, edge.Z, -edge.OutX, -edge.OutZ, approach);
                    if (gap < requiredGap)
                    {
                        return InteriorValidationResult.Fail(
                            $"Block {i} ({spec.Kind}) intrudes on edge {e} doorway axis (gap {gap:0.00}m < {requiredGap:0.00}m).");
                    }
                }

                walls.Add(wb);
            }

            var grid = new RoomNavGrid(
                0f, 0f, roomRadius + 1f,
                Array.Empty<PropBox>(),
                walls, lanes,
                widest.Radius, widest.Height, widest.CrouchHeight,
                0.25f, widest, 1.6f);

            // Every one of the 6 edges must have a free standing approach in the grid's single main connected region.
            for (int e = 0; e < 6; e++)
            {
                var edge = edgeMids[e];
                if (!DoorwayClearance.FreeApproach(grid, edge.X, edge.Z, edge.OutX, edge.OutZ, approach, false, out _, out _))
                {
                    return InteriorValidationResult.Fail(
                        $"Edge {e} has no reachable standing approach in main region for widest oni.");
                }
            }

            return InteriorValidationResult.Ok();
        }

        private static bool CornersInsideHex(WallBlock wb, float maxInradius)
        {
            float perpX = -wb.AxisZ;
            float perpZ = wb.AxisX;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    float cx = wb.CenterX + wb.AxisX * (sx * wb.HalfLength) + perpX * (sz * wb.HalfWidth);
                    float cz = wb.CenterZ + wb.AxisZ * (sx * wb.HalfLength) + perpZ * (sz * wb.HalfWidth);
                    for (int e = 0; e < 6; e++)
                    {
                        float angleRad = (60f + 60f * e) * (float)(Math.PI / 180.0);
                        float proj = cx * (float)Math.Cos(angleRad) + cz * (float)Math.Sin(angleRad);
                        if (proj > maxInradius)
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        private static float AxisGap(WallBlock block, float midX, float midZ, float inX, float inZ, float approach)
        {
            float nearest = float.MaxValue;
            for (float d = 0f; d <= approach + 1e-4f; d += 0.05f)
            {
                float px = midX + inX * d;
                float pz = midZ + inZ * d;
                float dist = block.DistanceTo(px, pz);
                if (dist < nearest)
                {
                    nearest = dist;
                }
            }

            return nearest;
        }

        /// <summary>
        /// Validates that a room-local <see cref="PropBox"/> does not overlap any <see cref="InteriorBlockSpec"/>
        /// in <paramref name="blocks"/> rotated by <paramref name="roomYawDegrees"/>.
        /// </summary>
        public static InteriorValidationResult ValidatePropAgainstStructures(
            PropBox prop,
            IReadOnlyList<InteriorBlockSpec> blocks,
            float roomYawDegrees = 0f,
            float clearanceMargin = 0.05f)
        {
            if (blocks == null || blocks.Count == 0)
            {
                return InteriorValidationResult.Ok();
            }

            for (int i = 0; i < blocks.Count; i++)
            {
                InteriorBlockSpec spec = blocks[i];
                WallBlock wb = spec.ToWorldWallBlock(0f, 0f, roomYawDegrees);
                if (wb.IntersectsPropBox(prop, clearanceMargin))
                {
                    return InteriorValidationResult.Fail(
                        $"Prop at ({prop.CenterX:0.00},{prop.CenterZ:0.00}) overlaps interior block {i} ({spec.Kind}) at yaw {roomYawDegrees:0}deg.");
                }
            }

            return InteriorValidationResult.Ok();
        }

        /// <summary>
        /// Validates that a room-local <see cref="PropBox"/> stays inside the hex room interior
        /// and keeps all 6 doorway axes clear for <see cref="DoorwayClearance.WidestOni"/>.
        /// </summary>
        public static InteriorValidationResult ValidatePropAgainstDoorways(
            PropBox prop,
            float roomRadius = HexGeometry.Radius,
            float clearanceMargin = 0.05f)
        {
            if (prop.Bottom < 0f || prop.Top <= prop.Bottom)
            {
                return InteriorValidationResult.Fail($"Prop has invalid vertical bounds [{prop.Bottom}, {prop.Top}].");
            }

            float apothem = roomRadius * (float)Math.Sqrt(3.0) * 0.5f;
            float maxInradius = apothem - WallMargin;
            var propBlock = new WallBlock(prop.CenterX, prop.CenterZ, 1f, 0f, prop.HalfX, prop.HalfZ, prop.Bottom, prop.Top);
            if (!CornersInsideHex(propBlock, maxInradius))
            {
                return InteriorValidationResult.Fail(
                    $"Prop at ({prop.CenterX:0.00},{prop.CenterZ:0.00}) extends outside hex interior wall margin.");
            }

            BodySpec widest = DoorwayClearance.WidestOni();
            float widestHalf = widest.ClearanceRadius(prop.Bottom, prop.Top);
            float approach = DoorwayClearance.Approach(DefaultDoorHalfOpening, widestHalf);
            float requiredGap = widestHalf + clearanceMargin;

            for (int e = 0; e < 6; e++)
            {
                float angleRad = (60f + 60f * e) * (float)(Math.PI / 180.0);
                float outX = (float)Math.Cos(angleRad);
                float outZ = (float)Math.Sin(angleRad);
                float midX = outX * apothem;
                float midZ = outZ * apothem;
                float gap = AxisGap(propBlock, midX, midZ, -outX, -outZ, approach);
                if (gap < requiredGap)
                {
                    return InteriorValidationResult.Fail(
                        $"Prop at ({prop.CenterX:0.00},{prop.CenterZ:0.00}) intrudes on edge {e} doorway axis (gap {gap:0.00}m < {requiredGap:0.00}m).");
                }
            }

            return InteriorValidationResult.Ok();
        }

        /// <summary>
        /// Validates a full set of <see cref="PlannedProp"/> items against planned <see cref="PlannedInteriorStructure"/>
        /// presets, all 6 doorway axes, and sibling props in the same room.
        /// </summary>
        public static InteriorValidationResult ValidatePlannedProps(
            IReadOnlyList<PlannedProp> props,
            IReadOnlyList<PlannedInteriorStructure> structures = null,
            float roomRadius = HexGeometry.Radius,
            float clearanceMargin = 0.05f)
        {
            if (props == null || props.Count == 0)
            {
                return InteriorValidationResult.Ok();
            }

            var structByRoom = new Dictionary<RoomId, PlannedInteriorStructure>();
            if (structures != null)
            {
                for (int i = 0; i < structures.Count; i++)
                {
                    structByRoom[structures[i].Room] = structures[i];
                }
            }

            var boxesByRoom = new Dictionary<RoomId, List<(PropKind Kind, PropBox Box)>>();

            for (int i = 0; i < props.Count; i++)
            {
                PlannedProp prop = props[i];
                IReadOnlyList<PropBox> boxes = PropShapes.Boxes(prop.Kind, prop.OffsetX, prop.OffsetZ, prop.AlongX);
                if (!boxesByRoom.TryGetValue(prop.Room, out List<(PropKind Kind, PropBox Box)> roomBoxes))
                {
                    roomBoxes = new List<(PropKind Kind, PropBox Box)>();
                    boxesByRoom[prop.Room] = roomBoxes;
                }

                bool hasStructure = structByRoom.TryGetValue(prop.Room, out PlannedInteriorStructure structure)
                    && structure.Preset != null
                    && structure.Preset.Blocks != null;

                for (int b = 0; b < boxes.Count; b++)
                {
                    PropBox box = boxes[b];
                    InteriorValidationResult doorRes = ValidatePropAgainstDoorways(box, roomRadius, clearanceMargin);
                    if (!doorRes.IsValid)
                    {
                        return InteriorValidationResult.Fail($"Room ({prop.Room.Q},{prop.Room.R}) {prop.Kind}: {doorRes.FailureReason}");
                    }

                    if (hasStructure)
                    {
                        InteriorValidationResult structRes = ValidatePropAgainstStructures(
                            box, structure.Preset.Blocks, structure.RotationStep * 60f, clearanceMargin);
                        if (!structRes.IsValid)
                        {
                            return InteriorValidationResult.Fail(
                                $"Room ({prop.Room.Q},{prop.Room.R}) {prop.Kind} vs {structure.Preset.Id}: {structRes.FailureReason}");
                        }
                    }

                    for (int prev = 0; prev < roomBoxes.Count; prev++)
                    {
                        if (box.Overlaps(roomBoxes[prev].Box, clearanceMargin))
                        {
                            return InteriorValidationResult.Fail(
                                $"Room ({prop.Room.Q},{prop.Room.R}) {prop.Kind} overlaps sibling {roomBoxes[prev].Kind}.");
                        }
                    }
                }

                for (int b = 0; b < boxes.Count; b++)
                {
                    roomBoxes.Add((prop.Kind, boxes[b]));
                }
            }

            return InteriorValidationResult.Ok();
        }
    }
}
