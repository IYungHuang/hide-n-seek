using System.Collections.Generic;
using UnityEngine;

namespace HideNSeek
{
    public class Room : MonoBehaviour
    {
        public Vector2Int Coord;
        public Vector3 Center;
        public float Size = 14f;
        public readonly List<Room> Neighbors = new List<Room>();
        public RoomHazard Hazard;

        /// <summary>Set on a floor that reconfigures: the room moves as a body of its own (null on floors 1-2).</summary>
        public RoomPlatform Platform;

        public void Connect(Room other)
        {
            if (other == null || other == this)
            {
                return;
            }

            if (!Neighbors.Contains(other))
            {
                Neighbors.Add(other);
            }

            if (!other.Neighbors.Contains(this))
            {
                other.Neighbors.Add(this);
            }
        }

        public bool IsConnectedTo(Room other)
        {
            return other != null && Neighbors.Contains(other);
        }
    }
}
