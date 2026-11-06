using System.Collections.Generic;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// One of a room's six edges (moving rooms, D-080), indexed by the room's own edge number from the way it was built. The room
    /// owns all of it and carries it: a wall in three pieces (left, right and the plug that closes the opening between them), the
    /// door and its frame when the room has a door on this edge, and the knee-high map copy of the plug. Whether the edge is a wall,
    /// an opening or a door facing nothing is switched with <see cref="SetState"/>; nothing is built or destroyed to change it.
    /// </summary>
    public sealed class RoomEdge
    {
        /// <summary>The wall pieces either side of the opening (null where the edge is the exit gate or a breached doorway).</summary>
        public GameObject WallLeft;
        public GameObject WallRight;

        /// <summary>The wall piece that closes the opening (named "Wall" like the rest). Null on a breached doorway.</summary>
        public GameObject Plug;

        /// <summary>The map camera's knee-high copy of <see cref="Plug"/>; it goes and comes with it.</summary>
        public GameObject PlugMap;

        /// <summary>This room's door on the edge, if it has one (it may be hidden because the neighbour's door is the one in use).</summary>
        public Door Door;

        /// <summary>The floor's own door that a door opened later (a repair) replaced, kept hidden so a reset can put it back.</summary>
        public Door Stashed;

        /// <summary>The door in <see cref="Door"/> was built after the floor was, to open a way.</summary>
        public bool DoorBuiltLater;

        /// <summary>The door posts, beam, frame model and their map copies; each hangs directly under the room.</summary>
        public readonly List<GameObject> FrameParts = new List<GameObject>();

        /// <summary>The edge is the exit gate (it has no walls of its own).</summary>
        public bool IsExit;

        /// <summary>The plug is in place (the edge is a wall). Always false where there is no plug.</summary>
        public bool PlugOn => Plug != null && Plug.activeSelf;

        /// <summary>The door and its frame are in play.</summary>
        public bool DoorShown => Door != null && Door.gameObject.activeSelf;

        public void SetState(bool plugOn, bool doorShown)
        {
            if (Plug != null)
            {
                Plug.SetActive(plugOn);
            }

            if (PlugMap != null)
            {
                PlugMap.SetActive(plugOn);
            }

            if (Door != null)
            {
                Door.SetShown(doorShown);
            }

            foreach (GameObject part in FrameParts)
            {
                if (part != null)
                {
                    part.SetActive(doorShown);
                }
            }
        }
    }
}
