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
        public List<Door> Doors { get; } = new List<Door>();
        public DoorNoiseLog NoiseLog { get; } = new DoorNoiseLog();

        /// <summary>Every low passage built this run, as plain terrain data for the oni's passage game.</summary>
        public IReadOnlyList<PassageInfo> Passages => passages;

        /// <summary>Goes up whenever a prop is added, so anything built from the props (navigation) knows to rebuild.</summary>
        public int PropVersion { get; private set; }

        public int RoomCount => byId.Count;

        public RoomMap(IMapLayout layout, IEnumerable<Room> rooms)
        {
            Layout = layout;
            foreach (Room room in rooms)
            {
                byId[ToId(room)] = room;
            }
        }

        public void AddDoorBody(IDoorBody body)
        {
            foreach (Door door in Doors)
            {
                door.AddBody(body);
            }
        }

        public void RemoveDoorBody(IDoorBody body)
        {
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
            PropVersion++;
        }

        /// <summary>
        /// Replaces every block <paramref name="owner"/> registered before with <paramref name="boxes"/>, each filed under
        /// the room nearest to it. A prop that moves calls this again with its new blocks, never twice for the same pose.
        /// </summary>
        public void SetPropBlocks(object owner, IReadOnlyList<PropBox> boxes)
        {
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

        public void ClearPropBlocks(object owner)
        {
            if (RemoveOwnedBlocks(owner))
            {
                PropVersion++;
            }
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
            }

            PropVersion++;
            return true;
        }

        private static bool SameBox(PropBox a, PropBox b) =>
            a.CenterX == b.CenterX && a.CenterZ == b.CenterZ && a.HalfX == b.HalfX && a.HalfZ == b.HalfZ &&
            a.Bottom == b.Bottom && a.Top == b.Top;

        public void AddPassage(PassageInfo info)
        {
            passages.Add(info);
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
