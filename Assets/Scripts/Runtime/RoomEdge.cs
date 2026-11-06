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

        /// <summary>
        /// The wall piece that closes the opening (named "Wall" like the rest). Null on a breached doorway. On a floor that moves rooms it
        /// is the root of the two halves of <see cref="Panels"/>, and always active.
        /// </summary>
        public GameObject Plug;

        /// <summary>The map camera's knee-high copy of <see cref="Plug"/>; it goes and comes with it. None where the plug is panels (their copies slide with them).</summary>
        public GameObject PlugMap;

        /// <summary>The plug as two sliding halves (floors that move rooms); null on a floor that stays still, where the plug is one block that is switched.</summary>
        public RoomEdgePanels Panels;

        /// <summary>This room's door on the edge, if it has one (it may be hidden because the neighbour's door is the one in use).</summary>
        public Door Door;

        /// <summary>The door in <see cref="Door"/> was built after the floor was, by a repair that opened a way here.</summary>
        public bool DoorBuiltLater;

        /// <summary>The door posts, beam, frame model and their map copies; each hangs directly under the room.</summary>
        public readonly List<GameObject> FrameParts = new List<GameObject>();

        /// <summary>The edge is the exit gate (it has no walls of its own).</summary>
        public bool IsExit;

        /// <summary>The edge is, or is closing to, a wall: the plug is in place (its panels shut or shutting). Always false where there is no plug.</summary>
        public bool PlugOn => Panels != null ? Panels.TargetShut : Plug != null && Plug.activeSelf;

        /// <summary>The wall is there in full (its panels have finished closing).</summary>
        public bool PlugFullyShut => Panels != null ? Panels.IsFullyShut : PlugOn;

        /// <summary>The door is in play: drawn, not slid into the wall.</summary>
        public bool DoorShown => Door != null && Door.gameObject.activeSelf && !Door.IsWithdrawn;

        /// <summary>The frame of the doorway is drawn.</summary>
        public bool FrameShown { get; private set; } = true;

        /// <summary>Shows or hides the doorway's frame on its own (a door that has slid into the wall leaves its frame until the rooms dock).</summary>
        public void SetFrameShown(bool shown)
        {
            FrameShown = shown;
            foreach (GameObject part in FrameParts)
            {
                if (part != null)
                {
                    part.SetActive(shown);
                }
            }
        }

        /// <summary>For a floor that stays still: a wall block that is on or off, and a door and frame that are in play or not.</summary>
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

            SetFrameShown(doorShown);
        }
    }
}
