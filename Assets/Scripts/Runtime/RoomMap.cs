using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Bridges the pure room graph to scene rooms and resolves world positions to rooms.</summary>
    public sealed class RoomMap
    {
        private readonly Dictionary<RoomId, Room> byId = new Dictionary<RoomId, Room>();

        public IMapLayout Layout { get; }
        public List<Door> Doors { get; } = new List<Door>();
        public DoorNoiseLog NoiseLog { get; } = new DoorNoiseLog();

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

        public static RoomId ToId(Room room) => new RoomId(room.Coord.x, room.Coord.y);

        public Room Get(RoomId id) => byId[id];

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
