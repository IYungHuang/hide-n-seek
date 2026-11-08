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

        private readonly List<SpikeDeadZone> deadZones = new List<SpikeDeadZone>();

        /// <summary>Patches of this room's floor where the spikes do not rise (D-082), in the room's own frame; they turn with it and stay until the round is reset.</summary>
        public IReadOnlyList<SpikeDeadZone> DeadZones => deadZones;

        /// <summary>Adds a zone (one equal to a zone already there is not added twice).</summary>
        public void AddDeadZone(SpikeDeadZone zone)
        {
            if (!deadZones.Contains(zone))
            {
                deadZones.Add(zone);
            }
        }

        public void ClearDeadZones() => deadZones.Clear();

        /// <summary>Whether the spikes do not rise at this point of the world.</summary>
        public bool IsDeadZone(Vector3 world)
        {
            if (deadZones.Count == 0)
            {
                return false;
            }

            Vector3 local = transform.InverseTransformPoint(world);
            foreach (SpikeDeadZone zone in deadZones)
            {
                if (zone.Contains(local.x, local.z))
                {
                    return true;
                }
            }

            return false;
        }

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
