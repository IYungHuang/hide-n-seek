using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public class Room : MonoBehaviour
    {
        /// <summary>Which room this is: the axial coordinate of the cell it was built on. It stays with the room when the room moves.</summary>
        public Vector2Int Coord;

        /// <summary>The cell the room stands on now, and how many 60 degree steps it is turned from the way it was built.</summary>
        public HexCell Cell;
        public int Turn;

        /// <summary>The six edges, indexed by the room's own edge number as built.</summary>
        public readonly RoomEdge[] Edges = new RoomEdge[6];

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
