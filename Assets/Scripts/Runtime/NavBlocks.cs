using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// What a room's nav grid is built from, shared by the onis (routing, steering) and the map builder (which keeps every door usable
    /// by every oni, <see cref="DoorwayClearance"/>): the props, the walls, door posts and cooling towers as turned in the world, and
    /// one lane per door where a body centred on the axis fits between the posts.
    /// </summary>
    public static class NavBlocks
    {
        private static readonly Collider[] wallHits = new Collider[256];

        private const int WallQueryMask = (1 << GrayboxLayers.TallWall) | (1 << GrayboxLayers.SeeThroughBarrier);

        /// <summary>The walls, door posts, cooling towers, interior structures and low corners of breached doorways within the room's grid: their box colliders, as turned in the world.</summary>
        public static List<WallBlock> WallsAround(Room room)
        {
            var walls = new List<WallBlock>();

            // Read Plan A interior structures directly from Room children so nav-only blocks (without colliders)
            // are included and always reflect the room's exact B-029 world position and rotation.
            InteriorStructureBlock[] structures = room.GetComponentsInChildren<InteriorStructureBlock>(false);
            for (int i = 0; i < structures.Length; i++)
            {
                InteriorStructureBlock structure = structures[i];
                if (!structure.BlocksMovement || structure.WalkableRamp)
                {
                    continue;
                }

                Transform st = structure.transform;
                Vector3 axis = st.right;
                axis.y = 0f;
                if (axis.sqrMagnitude < 1e-6f)
                {
                    axis = Vector3.right;
                }
                else
                {
                    axis.Normalize();
                }

                float halfLen = structure.HalfLength;
                float halfWid = structure.HalfWidth;
                if (halfLen <= 0f || halfWid <= 0f)
                {
                    if (structure.TryGetComponent(out BoxCollider fallbackBox))
                    {
                        WallBlock fb = Block(fallbackBox);
                        fb.Bottom = structure.Bottom;
                        fb.Top = structure.Top;
                        fb.KeptInLanes = true;
                        walls.Add(fb);
                    }
                    continue;
                }

                // WallBlock assumes HalfLength is along Axis; if HalfWidth is larger, rotate axis by 90 deg.
                if (halfWid > halfLen)
                {
                    axis = new Vector3(-axis.z, 0f, axis.x);
                    (halfLen, halfWid) = (halfWid, halfLen);
                }

                Vector3 pos = st.position;
                var block = new WallBlock(pos.x, pos.z, axis.x, axis.z, halfLen, halfWid, structure.Bottom, structure.Top);
                block.KeptInLanes = true;
                walls.Add(block);
            }

            float half = room.Size + 1f;
            Physics.SyncTransforms();
            int count = Physics.OverlapBoxNonAlloc(room.Center, new Vector3(half, 10f, half), wallHits, Quaternion.identity,
                WallQueryMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (wallHits[i].TryGetComponent(out InteriorStructureBlock _))
                {
                    continue;
                }

                if (wallHits[i] is BoxCollider box && (box.name == "Wall" || box.name == "DoorPost" || box.name == "Prop_CoolingTower"))
                {
                    // Panels that slide are read from where they are going (D-081): an open pair is no wall, a closing one is a wall now.
                    RoomEdgePanels panels = box.GetComponentInParent<RoomEdgePanels>();
                    if (panels != null)
                    {
                        if (panels.TargetShut && panels.TryClosedPose(box, out Vector3 closedCentre, out Quaternion closedRotation))
                        {
                            walls.Add(Block(box, closedCentre, closedRotation));
                        }

                        continue;
                    }

                    WallBlock block = Block(box);
                    block.KeptInLanes = box.name == "Prop_CoolingTower";
                    walls.Add(block);
                }
                else if (wallHits[i] is BoxCollider corner && corner.name.StartsWith("BreachedCorner_") && corner.bounds.min.y - room.Center.y < RigidCharacter.MaxStep)
                {
                    // A breached doorway's low corners (0.55 m blocks on the floor at each side) narrow it to 2.5 m at knee height:
                    // the Breaker's lower body fits only within 0.57 m of the middle. The top corners are above every body.
                    WallBlock block = Block(corner);
                    block.Bottom = 0f;
                    block.Top = corner.bounds.max.y - room.Center.y;
                    walls.Add(block);
                }
            }

            return walls;
        }

        /// <summary>A box collider's footprint as turned in the world (its long side as the axis).</summary>
        public static WallBlock Block(BoxCollider box)
        {
            return Block(box, box.transform.TransformPoint(box.center), box.transform.rotation);
        }

        /// <summary>The same for a box standing at <paramref name="centre"/> turned <paramref name="rotation"/> (where it will be, not where it is).</summary>
        public static WallBlock Block(BoxCollider box, Vector3 centre, Quaternion rotation)
        {
            Transform t = box.transform;
            Vector3 size = Vector3.Scale(box.size, t.lossyScale);
            Vector3 axis = rotation * Vector3.right;
            float halfLength = size.x * 0.5f, halfWidth = size.z * 0.5f;
            if (size.z > size.x)
            {
                axis = rotation * Vector3.forward;
                halfLength = size.z * 0.5f;
                halfWidth = size.x * 0.5f;
            }

            axis.y = 0f;
            axis.Normalize();
            return new WallBlock(centre.x, centre.z, axis.x, axis.z, halfLength, halfWidth);
        }

        /// <summary>The way through a doorway for <paramref name="body"/>: lane, line-up distance and half the opening (<see cref="DoorwayClearance"/>).</summary>
        public static void DoorLane(Door door, BodySpec body, out float lane, out float approach, out float half)
        {
            float width = body.ClearanceRadius(0f, body.Height);
            half = door != null && door.Definition != null ? door.Definition.OpeningWidth * 0.5f : 0.9f;
            float leaf = door != null && door.LeafLength > 0f ? door.LeafLength : half;
            lane = DoorwayClearance.Lane(half, width);
            approach = DoorwayClearance.Approach(leaf, width);
        }

        /// <summary>
        /// One strip per door of the room along the door's axis, as far as the body lines up in front (and as far again behind):
        /// as wide as the room the body has between the posts when centred, but never narrower than a little over half a grid
        /// cell, so a row of cells always runs through.
        /// </summary>
        public static List<WallBlock> DoorLanes(RoomMap map, Room room, BodySpec body, bool everyEdge = false)
        {
            var lanes = new List<WallBlock>();
            RoomId id = RoomMap.ToId(room);
            foreach (Door door in map.Doors)
            {
                if (door == null || (!door.RoomA.Equals(id) && !door.RoomB.Equals(id)))
                {
                    continue;
                }

                DoorLane(door, body, out float lane, out float approach, out _);
                Vector3 axis = door.Normal;
                axis.y = 0f;
                axis.Normalize();
                Vector3 mid = door.Midpoint;
                lanes.Add(new WallBlock(mid.x, mid.z, axis.x, axis.z, approach + DoorwayClearance.FurtherBack, Mathf.Max(lane, 0.15f)));
            }

            if (everyEdge)
            {
                // A floor that moves its rooms may put a door on any edge: keep a lane open in front of each (placement checks).
                DoorLane(null, body, out float lane, out float approach, out _);
                for (int e = 0; e < 6; e++)
                {
                    EdgeAxis(room, e, out Vector3 mid, out Vector3 axis);
                    lanes.Add(new WallBlock(mid.x, mid.z, axis.x, axis.z, approach + DoorwayClearance.FurtherBack, Mathf.Max(lane, 0.15f)));
                }
            }

            return lanes;
        }

        /// <summary>The middle and outward normal of edge <paramref name="edge"/> (the room's own number, as built) as the room stands now.</summary>
        public static void EdgeAxis(Room room, int edge, out Vector3 midpoint, out Vector3 axis)
        {
            float angle = Mathf.Deg2Rad * (60f + 60f * edge);
            Vector3 built = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 world = room.transform.TransformDirection(built);
            world.y = 0f;
            axis = world.normalized;
            midpoint = room.Center + axis * (room.Size * Mathf.Sqrt(3f) * 0.5f);
        }

        /// <summary>
        /// Metres a cooling tower keeps beyond the widest oni's half width from a door's way in: the body's measured boxes reach a little past
        /// the half width at their corners (Breaker 0.83-0.85 m against 0.79 m), and a grid cell is 0.25 m.
        /// </summary>
        public const float TowerMargin = 0.1f;

        /// <summary>
        /// How near <paramref name="block"/> comes to the way in through a door: the straight line from the door's middle
        /// <paramref name="midpoint"/> <paramref name="approach"/> metres along <paramref name="inward"/> (into the room), where a body coming
        /// through walks before it is clear of the leaves and can turn.
        /// </summary>
        public static float AxisGap(WallBlock block, Vector3 midpoint, Vector3 inward, float approach)
        {
            float nearest = float.MaxValue;
            for (float d = 0f; d <= approach + 1e-4f; d += 0.05f)
            {
                Vector3 p = midpoint + inward * d;
                nearest = Mathf.Min(nearest, block.DistanceTo(p.x, p.z));
            }

            return nearest;
        }

        /// <summary>Whether <paramref name="body"/> can line up in front of edge <paramref name="edge"/> of the room, door or not.</summary>
        public static bool EdgeFits(RoomNavGrid grid, Room room, int edge, BodySpec body, bool allowCrouch)
        {
            if (grid == null)
            {
                return true;
            }

            EdgeAxis(room, edge, out Vector3 mid, out Vector3 axis);
            DoorLane(null, body, out _, out float approach, out _);
            return DoorwayClearance.FreeApproach(grid, mid.x, mid.z, axis.x, axis.z, approach, allowCrouch, out _, out _);
        }

        /// <summary>The room's grid for <paramref name="body"/>, or null for an empty room with no props and no fixed interior obstacles.</summary>
        public static RoomNavGrid Grid(RoomMap map, Room room, BodySpec body, float walkSpeed, IReadOnlyList<PropBox> props = null, List<WallBlock> walls = null, bool everyEdge = false)
        {
            props ??= map.PropsIn(RoomMap.ToId(room));
            walls ??= WallsAround(room);
            bool hasInterior = false;
            for (int i = 0; i < walls.Count; i++)
            {
                if (walls[i].KeptInLanes)
                {
                    hasInterior = true;
                    break;
                }
            }

            return props.Count == 0 && !hasInterior
                ? null
                : new RoomNavGrid(room.Center.x, room.Center.z, room.Size + 1f, props, walls, DoorLanes(map, room, body, everyEdge),
                    body.Radius, body.Height, body.CrouchHeight, 0.25f, body, walkSpeed);
        }

        /// <summary>
        /// <paramref name="body"/> can walk up to the door between <paramref name="room"/> and <paramref name="other"/> from inside
        /// <paramref name="room"/> (<see cref="DoorwayClearance.FreeApproach"/> on <paramref name="grid"/>).
        /// </summary>
        public static bool SideFits(RoomMap map, RoomNavGrid grid, Room room, Room other, BodySpec body, bool allowCrouch)
        {
            if (grid == null)
            {
                return true;
            }

            Door door = map.GetDoorBetween(RoomMap.ToId(room), RoomMap.ToId(other));
            Vector3 mid = (room.Center + other.Center) * 0.5f;
            Vector3 axis = (other.Center - room.Center).normalized;
            DoorLane(door, body, out _, out float approach, out _);
            return DoorwayClearance.FreeApproach(grid, mid.x, mid.z, axis.x, axis.z, approach, allowCrouch, out _, out _);
        }
    }
}
