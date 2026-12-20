using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>A prop to place: its room and where in the room (offset from the room's centre).</summary>
    public struct PlannedProp
    {
        public RoomId Room;
        public PropKind Kind;
        public float OffsetX;
        public float OffsetZ;
        public bool AlongX;
    }

    /// <summary>
    /// Decides which rooms get which props for one run, from the run's random source. Props stand toward the room's
    /// corners, so the straight lines from the centre to every door stay clear. Where a fallen prop could seal the only
    /// door, in a dead-end room, nothing movable starts (physics decides where the rest end up).
    /// </summary>
    public static class PropPlanner
    {
        public const float DefaultSpotRadius = 4.2f;

        /// <summary>Passages sit a little further out and lie along X, so both mouths open into the open room.</summary>
        public const float PassageSpotRadius = 4.4f;

        public const int MaxPerRoom = 2;

        // Room corners lie at 30 + 60k degrees (x = cos, z = sin); doors sit between them.
        private const int CornerCount = 6;

        /// <param name="takenCorners">Corners something else already stands in (such as the cooling tower); no prop goes there.</param>
        public static List<PlannedProp> Plan(IMapLayout layout, IEnumerable<RoomId> keepEmpty, IRandom random, float spotRadius,
            IEnumerable<(RoomId Room, int Corner)> takenCorners = null)
        {
            return Plan(layout, keepEmpty, random, spotRadius, takenCorners, null);
        }

        /// <summary>
        /// Plans props while also enforcing geometric non-overlap against <paramref name="interiorStructures"/>
        /// (pillars, partitions, wire mesh, platforms) in addition to <paramref name="takenCorners"/>.
        /// </summary>
        public static List<PlannedProp> Plan(IMapLayout layout, IEnumerable<RoomId> keepEmpty, IRandom random, float spotRadius,
            IEnumerable<(RoomId Room, int Corner)> takenCorners,
            IReadOnlyList<PlannedInteriorStructure> interiorStructures)
        {
            HashSet<RoomId> empty = new HashSet<RoomId>(keepEmpty);
            HashSet<(RoomId, int)> taken = takenCorners == null
                ? new HashSet<(RoomId, int)>()
                : new HashSet<(RoomId, int)>(takenCorners);
            Dictionary<RoomId, PlannedInteriorStructure> structuresByRoom = null;
            if (interiorStructures != null && interiorStructures.Count > 0)
            {
                structuresByRoom = new Dictionary<RoomId, PlannedInteriorStructure>(interiorStructures.Count);
                for (int i = 0; i < interiorStructures.Count; i++)
                {
                    PlannedInteriorStructure item = interiorStructures[i];
                    structuresByRoom[item.Room] = item;
                    if (item.OccupiedCorners != null)
                    {
                        for (int c = 0; c < item.OccupiedCorners.Count; c++)
                        {
                            taken.Add((item.Room, item.OccupiedCorners[c]));
                        }
                    }
                }
            }
            List<RoomId> rooms = new List<RoomId>();
            foreach (RoomId room in layout.Rooms)
            {
                if (!empty.Contains(room))
                {
                    rooms.Add(room);
                }
            }

            HashSet<RoomId> deadEnds = new HashSet<RoomId>();
            foreach (RoomId room in rooms)
            {
                if (IsDeadEnd(layout, room))
                {
                    deadEnds.Add(room);
                }
            }

            List<PlannedProp> plan = new List<PlannedProp>();
            List<int> corners = new List<int>(CornerCount);
            foreach (RoomId room in rooms)
            {
                int count = random.NextInt(MaxPerRoom + 1);
                corners.Clear();
                for (int i = 0; i < CornerCount; i++)
                {
                    if (!taken.Contains((room, i)))
                    {
                        corners.Add(i);
                    }
                }

                for (int n = 0; n < count && corners.Count > 0; n++)
                {
                    int pick = random.NextInt(corners.Count);
                    int corner = corners[pick];
                    corners.RemoveAt(pick);
                    PropKind kind = (PropKind)random.NextInt(5);
                    if (kind == PropKind.LowPassage && !TakesPassage(corner))
                    {
                        kind = PropKind.Crate;
                    }

                    if (deadEnds.Contains(room) && PropCatalog.For(kind).Movable)
                    {
                        kind = PropKind.Crate;
                    }

                    PlannedProp candidate = At(room, kind, corner, spotRadius);
                    if (IsClearOfInteriorStructure(candidate, structuresByRoom))
                    {
                        plan.Add(candidate);
                    }
                }
            }

            Ensure(plan, rooms, deadEnds, taken, structuresByRoom, PropKind.LowPassage, spotRadius, random);
            Ensure(plan, rooms, deadEnds, taken, structuresByRoom, PropKind.Crate, spotRadius, random);
            Ensure(plan, rooms, deadEnds, taken, structuresByRoom, PropKind.GasCylinder, spotRadius, random);
            Ensure(plan, rooms, deadEnds, taken, structuresByRoom, PropKind.RoboticArm, spotRadius, random);
            AddLooseProps(plan, rooms, deadEnds, taken, structuresByRoom, spotRadius, random);
            return plan;
        }

        private static bool IsClearOfInteriorStructure(PlannedProp prop, Dictionary<RoomId, PlannedInteriorStructure> structuresByRoom)
        {
            if (structuresByRoom == null || !structuresByRoom.TryGetValue(prop.Room, out PlannedInteriorStructure structure))
            {
                return true;
            }

            if (structure.Preset == null || structure.Preset.Blocks == null || structure.Preset.Blocks.Count == 0)
            {
                return true;
            }

            float yawDeg = structure.RotationStep * 60f;
            IReadOnlyList<PropBox> boxes = PropShapes.Boxes(prop.Kind, prop.OffsetX, prop.OffsetZ, prop.AlongX);
            for (int b = 0; b < boxes.Count; b++)
            {
                if (!InteriorPlacementValidator.ValidatePropAgainstStructures(boxes[b], structure.Preset.Blocks, yawDeg).IsValid)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// After everything else: each room may get one loose piece (a single cylinder or a small crate) in a corner that is
        /// still free, so the layout drawn before it is unchanged. A dead end only gets the crate, which a player can lift.
        /// </summary>
        private static void AddLooseProps(List<PlannedProp> plan, List<RoomId> rooms, HashSet<RoomId> deadEnds,
            HashSet<(RoomId, int)> taken, Dictionary<RoomId, PlannedInteriorStructure> structuresByRoom,
            float spotRadius, IRandom random)
        {
            List<int> free = new List<int>(CornerCount);
            foreach (RoomId room in rooms)
            {
                bool has = random.NextInt(2) == 1;
                PropKind kind = random.NextInt(2) == 0 ? PropKind.SingleCylinder : PropKind.SmallCrate;
                if (!has)
                {
                    continue;
                }

                if (deadEnds.Contains(room))
                {
                    kind = PropKind.SmallCrate;
                }

                free.Clear();
                for (int corner = 0; corner < CornerCount; corner++)
                {
                    if (!taken.Contains((room, corner))
                        && !plan.Exists(p => p.Room.Equals(room) && CornerOf(p) == corner)
                        && IsClearOfInteriorStructure(At(room, kind, corner, spotRadius), structuresByRoom))
                    {
                        free.Add(corner);
                    }
                }

                if (free.Count > 0)
                {
                    plan.Add(At(room, kind, free[random.NextInt(free.Count)], spotRadius));
                }
            }
        }

        /// <summary>The corner a planned prop stands toward (from its offset angle).</summary>
        private static int CornerOf(PlannedProp prop)
        {
            double degrees = Math.Atan2(prop.OffsetZ, prop.OffsetX) * 180.0 / Math.PI;
            return ((int)Math.Round((degrees - 30.0) / 60.0) % CornerCount + CornerCount) % CornerCount;
        }

        /// <summary>A room with exactly one way in or out.</summary>
        public static bool IsDeadEnd(IMapLayout layout, RoomId room) => layout.Neighbors(room).Count == 1;

        /// <summary>A passage is laid along X, so it only fits the two corners straight north and south of the centre.</summary>
        private static bool TakesPassage(int corner) => corner == 1 || corner == 4;

        private static PlannedProp At(RoomId room, PropKind kind, int corner, float spotRadius)
        {
            bool passage = kind == PropKind.LowPassage;
            float radius = passage ? PassageSpotRadius : spotRadius;
            double angle = Math.PI / 180.0 * (30.0 + 60.0 * corner);
            return new PlannedProp
            {
                Room = room,
                Kind = kind,
                OffsetX = (float)(Math.Cos(angle) * radius),
                OffsetZ = (float)(Math.Sin(angle) * radius),
                AlongX = passage
            };
        }

        /// <summary>Every run gets at least one of <paramref name="kind"/>, in a free corner of some room.</summary>
        private static void Ensure(List<PlannedProp> plan, List<RoomId> rooms, HashSet<RoomId> deadEnds, HashSet<(RoomId, int)> taken,
            Dictionary<RoomId, PlannedInteriorStructure> structuresByRoom, PropKind kind,
            float spotRadius, IRandom random)
        {
            if (rooms.Count == 0 || plan.Exists(p => p.Kind == kind))
            {
                return;
            }

            bool movable = PropCatalog.For(kind).Movable;
            int start = random.NextInt(rooms.Count);
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomId room = rooms[(start + i) % rooms.Count];
                if (movable && deadEnds.Contains(room))
                {
                    continue;
                }

                for (int corner = 0; corner < CornerCount; corner++)
                {
                    if (taken.Contains((room, corner)) || (kind == PropKind.LowPassage && !TakesPassage(corner)))
                    {
                        continue;
                    }

                    PlannedProp candidate = At(room, kind, corner, spotRadius);
                    if (IsClearOfInteriorStructure(candidate, structuresByRoom) &&
                        !plan.Exists(p => p.Room.Equals(room) && CornerOf(p) == corner))
                    {
                        plan.Add(candidate);
                        return;
                    }
                }
            }
        }
    }
}
