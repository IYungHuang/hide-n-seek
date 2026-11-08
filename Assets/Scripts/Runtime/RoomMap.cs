using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Bridges the pure room graph to scene rooms and resolves world positions to rooms.</summary>
    public sealed class RoomMap
    {
        private readonly Dictionary<RoomId, Room> byId = new Dictionary<RoomId, Room>();
        private readonly Dictionary<RoomId, List<PropBox>> props = new Dictionary<RoomId, List<PropBox>>();
        private readonly Dictionary<object, List<(RoomId Room, PropBox Box)>> ownedBlocks =
            new Dictionary<object, List<(RoomId Room, PropBox Box)>>();
        private readonly List<PassageInfo> passages = new List<PassageInfo>();
        private static readonly List<PropBox> NoProps = new List<PropBox>();

        public IMapLayout Layout { get; }

        /// <summary>Where each room stands now and which way it is turned (null for maps built without one, such as a test arena).</summary>
        public FloorArrangement Arrangement { get; }

        /// <summary>Which edges of each room have doors, and of what kind.</summary>
        public RoomDoors RoomDoors { get; }
        public List<Door> Doors { get; } = new List<Door>();
        public DoorNoiseLog NoiseLog { get; } = new DoorNoiseLog();

        /// <summary>Every low passage built this run, as plain terrain data for the oni's passage game.</summary>
        public IReadOnlyList<PassageInfo> Passages => passages;

        /// <summary>Goes up whenever a prop is added, so anything built from the props (navigation) knows to rebuild.</summary>
        public int PropVersion { get; private set; }

        private readonly Dictionary<RoomId, int> roomPropVersions = new Dictionary<RoomId, int>();

        /// <summary>
        /// Changes when what stands in this room changes. A nav grid is costly (all the rooms' grids together took a frame 150-250 ms, the user's recording, 2026-11-07),
        /// so a prop that moved costs only its own room's. Anything that changes the whole map changes <see cref="PropVersion"/> without a room's, and every room's version follows it.
        /// </summary>
        public (int Map, int Room) PropVersionOf(RoomId room) =>
            (wholeMapVersion, roomPropVersions.TryGetValue(room, out int version) ? version : 0);

        private int wholeMapVersion;

        private void BumpRoom(RoomId room)
        {
            roomPropVersions.TryGetValue(room, out int version);
            roomPropVersions[room] = version + 1;
            PropVersion++;
        }

        public int RoomCount => byId.Count;

        /// <summary>The cracked walls of the floor (D-082), kept by <see cref="ReconfigDirector"/>; empty on a floor that does not move.</summary>
        public List<CrackedWall> Cracks { get; } = new List<CrackedWall>();

        /// <summary>
        /// The cracked wall a body at <paramref name="point"/> facing <paramref name="facing"/> (planar) can hit: within <paramref name="reach"/> of
        /// its wall and within <see cref="CrackRules.KickAngleDegrees"/> of straight at it; the nearest if several. Null if none (or the
        /// wall is not one that can be hit just now, see <see cref="CrackedWall.IsHittable"/>).
        /// </summary>
        public CrackedWall CrackNear(Vector3 point, Vector3 facing, float reach)
        {
            CrackedWall best = null;
            float bestDistance = float.MaxValue;
            facing.y = 0f;
            foreach (CrackedWall crack in Cracks)
            {
                if (crack != null && crack.TryReach(point, facing, reach, out float distance) && distance < bestDistance)
                {
                    best = crack;
                    bestDistance = distance;
                }
            }

            return best;
        }

        /// <summary>The standing cracked wall between rooms <paramref name="a"/> and <paramref name="b"/>, if there is one (an oni can bash through it).</summary>
        public CrackedWall CrackBetween(RoomId a, RoomId b)
        {
            for (int i = 0; i < Cracks.Count; i++)
            {
                if (Cracks[i] != null && Cracks[i].Joins(a, b))
                {
                    return Cracks[i];
                }
            }

            return null;
        }

        /// <summary>The crack whose plug <paramref name="collider"/> belongs to, if any.</summary>
        public CrackedWall CrackOf(Collider collider)
        {
            for (int i = 0; i < Cracks.Count; i++)
            {
                if (Cracks[i] != null && Cracks[i].OwnsCollider(collider))
                {
                    return Cracks[i];
                }
            }

            return null;
        }

        public RoomMap(IMapLayout layout, IEnumerable<Room> rooms, FloorArrangement arrangement = null, RoomDoors roomDoors = null)
        {
            Layout = layout;
            Arrangement = arrangement;
            RoomDoors = roomDoors;
            foreach (Room room in rooms)
            {
                byId[ToId(room)] = room;
            }
        }

        private readonly List<IDoorBody> doorBodies = new List<IDoorBody>();

        /// <summary>The bodies that push and obstruct doors; every door in play knows them, and a door that comes into play is given them.</summary>
        public IReadOnlyList<IDoorBody> DoorBodies => doorBodies;

        public IEnumerable<Room> Rooms => byId.Values;

        /// <summary>Every room's floor collider: door leaves ignore them (see <see cref="Door.Floors"/>).</summary>
        public List<Collider> FloorColliders { get; } = new List<Collider>();

        /// <summary>Builds a swing (or other) door on a room's own edge as the room stands now, with its frame; set by the builder of the floor.</summary>
        public System.Func<Room, int, EdgeDoorKind, RoomEdge> EdgeDoorBuilder;

        public void SetDoorBodies(IEnumerable<IDoorBody> bodies)
        {
            doorBodies.Clear();
            doorBodies.AddRange(bodies);
            foreach (Door door in Doors)
            {
                door.SetBodies(doorBodies);
            }
        }

        public void AddDoorBody(IDoorBody body)
        {
            if (!doorBodies.Contains(body))
            {
                doorBodies.Add(body);
            }

            foreach (Door door in Doors)
            {
                door.AddBody(body);
            }
        }

        public void RemoveDoorBody(IDoorBody body)
        {
            doorBodies.Remove(body);
            foreach (Door door in Doors)
            {
                door.RemoveBody(body);
            }
        }

        /// <summary>Finds the door connecting room A and room B, if one exists.</summary>
        public Door GetDoorBetween(RoomId a, RoomId b)
        {
            for (int i = 0; i < Doors.Count; i++)
            {
                Door d = Doors[i];
                if (d != null && ((d.RoomA == a && d.RoomB == b) || (d.RoomA == b && d.RoomB == a)))
                {
                    return d;
                }
            }
            return null;
        }

        /// <summary>Whether an oni can physically pass through the door connecting room A and room B.</summary>
        public bool CanOniPassBetween(RoomId a, RoomId b)
        {
            Door door = GetDoorBetween(a, b);
            return door == null || door.CanOniPass();
        }

        /// <summary>The prop blocks standing in a room, in world x/z with heights above the floor.</summary>
        public IReadOnlyList<PropBox> PropsIn(RoomId room) =>
            props.TryGetValue(room, out List<PropBox> list) ? list : NoProps;

        public void AddProp(RoomId room, PropBox box)
        {
            if (!props.TryGetValue(room, out List<PropBox> list))
            {
                list = new List<PropBox>();
                props[room] = list;
            }

            list.Add(box);
            BumpRoom(room);
        }

        /// <summary>
        /// Replaces every block <paramref name="owner"/> registered before with <paramref name="boxes"/>, each filed under
        /// the room nearest to it. A prop that moves calls this again with its new blocks, never twice for the same pose.
        /// </summary>
        public void SetPropBlocks(object owner, IReadOnlyList<PropBox> boxes)
        {
            if (AreFiledAlready(owner, boxes))
            {
                return;
            }

            RemoveOwnedBlocks(owner);
            List<(RoomId Room, PropBox Box)> mine = new List<(RoomId Room, PropBox Box)>(boxes.Count);
            foreach (PropBox box in boxes)
            {
                Room nearest = Nearest(new Vector3(box.CenterX, 0f, box.CenterZ));
                if (nearest == null)
                {
                    continue;
                }

                RoomId room = ToId(nearest);
                AddProp(room, box);
                mine.Add((room, box));
            }

            ownedBlocks[owner] = mine;
        }

        /// <summary>How far a block may have moved (m) and still be the one filed: the grid's cells are 0.25 m, and a prop rocked in place has not gone anywhere.</summary>
        private const float SameBlockSlack = 0.02f;

        private bool AreFiledAlready(object owner, IReadOnlyList<PropBox> boxes)
        {
            if (!ownedBlocks.TryGetValue(owner, out List<(RoomId Room, PropBox Box)> filed) || filed.Count != boxes.Count)
            {
                return false;
            }

            for (int i = 0; i < boxes.Count; i++)
            {
                PropBox a = filed[i].Box, b = boxes[i];
                if (Mathf.Abs(a.CenterX - b.CenterX) > SameBlockSlack || Mathf.Abs(a.CenterZ - b.CenterZ) > SameBlockSlack
                    || Mathf.Abs(a.HalfX - b.HalfX) > SameBlockSlack || Mathf.Abs(a.HalfZ - b.HalfZ) > SameBlockSlack
                    || Mathf.Abs(a.Bottom - b.Bottom) > SameBlockSlack || Mathf.Abs(a.Top - b.Top) > SameBlockSlack
                    || a.Mass != b.Mass || a.Friction != b.Friction)
                {
                    return false;
                }
            }

            return true;
        }

        public void ClearPropBlocks(object owner)
        {
            RemoveOwnedBlocks(owner);
        }

        private bool RemoveOwnedBlocks(object owner)
        {
            if (!ownedBlocks.TryGetValue(owner, out List<(RoomId Room, PropBox Box)> mine))
            {
                return false;
            }

            ownedBlocks.Remove(owner);
            foreach ((RoomId room, PropBox box) in mine)
            {
                if (props.TryGetValue(room, out List<PropBox> list))
                {
                    int at = list.FindIndex(b => SameBox(b, box));
                    if (at >= 0)
                    {
                        list.RemoveAt(at);
                    }
                }

                BumpRoom(room);
            }

            return true;
        }

        private static bool SameBox(PropBox a, PropBox b) =>
            a.CenterX == b.CenterX && a.CenterZ == b.CenterZ && a.HalfX == b.HalfX && a.HalfZ == b.HalfZ &&
            a.Bottom == b.Bottom && a.Top == b.Top;

        public void AddPassage(PassageInfo info, Transform root = null)
        {
            passages.Add(info);
            passageRoots.Add(root);
            wholeMapVersion++;
            PropVersion++;
        }

        private sealed class FixedProp
        {
            public RoomId Room;
            public PropBox Box;
            public Collider Source;
            public bool IsTower;
        }

        private readonly List<FixedProp> fixedProps = new List<FixedProp>();
        private readonly List<Transform> passageRoots = new List<Transform>();

        /// <summary>
        /// A block of a fixed prop (bolted down, carried by its room): filed like <see cref="AddProp"/>, and remembered with the collider it
        /// comes from so <see cref="RebuildAfterMove"/> can file it again where the room has taken it.
        /// </summary>
        public void AddFixedProp(RoomId room, PropBox box, Collider source, bool isTower)
        {
            fixedProps.Add(new FixedProp { Room = room, Box = box, Source = source, IsTower = isTower });
            AddProp(room, box);
        }

        /// <summary>
        /// The rooms have moved: every fixed block is filed again from its collider as the room carries it now (a block is axis-aligned, so a
        /// prop turned off the axes takes the box round it, more than it fills rather than less; a cooling tower takes the largest box inside
        /// its turned footprint), the low passages move with their rooms (a room with one does not turn) and movable props file where they
        /// lie. Navigation built from props rebuilds on the next read.
        /// </summary>
        public void RebuildAfterMove()
        {
            Physics.SyncTransforms();
            foreach (FixedProp fixedProp in fixedProps)
            {
                if (fixedProp.Source == null)
                {
                    continue;
                }

                if (props.TryGetValue(fixedProp.Room, out List<PropBox> list))
                {
                    int at = list.FindIndex(b => SameBox(b, fixedProp.Box));
                    if (at >= 0)
                    {
                        list.RemoveAt(at);
                    }
                }

                Transform t = fixedProp.Source.transform;
                Bounds bounds = fixedProp.Source.bounds;
                PropBox fresh = fixedProp.IsTower
                    ? GrayboxProps.InscribedTowerBox(t.position, t.eulerAngles.y)
                    : new PropBox(bounds.center.x, bounds.center.z, bounds.extents.x, bounds.extents.z, bounds.min.y, bounds.max.y);
                fixedProp.Box = fresh;
                if (!props.TryGetValue(fixedProp.Room, out list))
                {
                    list = new List<PropBox>();
                    props[fixedProp.Room] = list;
                }

                list.Add(fresh);
            }

            for (int i = 0; i < passages.Count; i++)
            {
                if (i < passageRoots.Count && passageRoots[i] != null)
                {
                    passages[i] = new PassageInfo(passageRoots[i].position.x, passageRoots[i].position.z, passages[i].AlongX);
                }
            }

            foreach (IPhysicalProp prop in PhysicalProps.All)
            {
                if (prop is PhysicalProp movable && movable != null)
                {
                    movable.RefileBlocks();
                }
            }

            wholeMapVersion++;
            PropVersion++;
        }

        /// <summary>The index of the passage whose zone (footprint plus <paramref name="margin"/> past the mouths) holds the point, or -1.</summary>
        public int PassageAt(float x, float z, float margin)
        {
            for (int i = 0; i < passages.Count; i++)
            {
                if (passages[i].InZone(x, z, margin))
                {
                    return i;
                }
            }

            return -1;
        }

        public static RoomId ToId(Room room) => new RoomId(room.Coord.x, room.Coord.y);

        public Room Get(RoomId id)
        {
            if (byId.TryGetValue(id, out Room room))
            {
                return room;
            }
            foreach (Room fallback in byId.Values)
            {
                return fallback;
            }
            return null;
        }

        /// <summary>Room whose center is closest in the XZ plane. Exact for a regular hex tiling.</summary>
        public Room Nearest(Vector3 position)
        {
            Room best = null;
            float bestSqr = float.MaxValue;
            foreach (Room room in byId.Values)
            {
                float dx = room.Center.x - position.x;
                float dz = room.Center.z - position.z;
                float sqr = dx * dx + dz * dz;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = room;
                }
            }

            return best;
        }
    }
}
