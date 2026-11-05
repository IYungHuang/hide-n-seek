using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Makes the rooms' walls and doors match what the layout says (moving rooms, D-080): after rooms have changed cells or turned,
    /// each edge is a wall, an opening with one room's door in use, or a door that faces nothing and is locked. Nothing is built or
    /// destroyed but the few swing doors a repair opens; everything else is switched.
    /// <para>
    /// Openings and doors apply at once. A wall coming back (the plug of an edge that is no longer open) waits until
    /// <see cref="CloseWalls"/> is called, which the director does when the rooms have closed up: before that the gap is still there. A
    /// plug does not come on over a body (physics would throw it any way it likes): whoever stands where it goes is first carried out of
    /// it at <see cref="PlugClearSpeed"/>, along the edge's normal to the side its middle is on, and the plug comes on when nothing is in it.
    /// </para>
    /// </summary>
    public static class RoomEdgeApplier
    {
        /// <summary>Speed (m/s) at which a body in the way of a returning wall is carried out of it: a walking pace, so nobody is flung.</summary>
        public const float PlugClearSpeed = 1.5f;

        /// <summary>
        /// Applies the layout (already refreshed) and opens <paramref name="newDoors"/> (rooms and own edges; from
        /// <see cref="ArrangementConnectivity.Repair"/>): an edge with no door gets an ordinary swing door and frame, built as it stands now;
        /// one whose door is of another kind has that door replaced by a swing door.
        /// </summary>
        public static void Apply(RoomMap map, IReadOnlyList<(RoomId Room, int LocalEdge)> newDoors)
        {
            foreach ((RoomId roomId, int local) in newDoors)
            {
                Room room = map.Get(roomId);
                if (room == null || map.EdgeDoorBuilder == null)
                {
                    continue;
                }

                RoomEdge edge = room.Edges[local];
                if (edge.Door == null || edge.Door.Kind != DoorKind.StandardSwing)
                {
                    map.EdgeDoorBuilder(room, local, EdgeDoorKind.Swing);
                }
            }

            Refresh(map, false);
        }

        /// <summary>The rooms have closed up: the walls that are due come on (each once nothing stands in it).</summary>
        public static void CloseWalls(RoomMap map)
        {
            foreach (PendingPlug pending in map.PendingPlugs)
            {
                map.EnsurePlugCloser().Add(pending);
            }

            map.PendingPlugs.Clear();
        }

        /// <summary>
        /// A floor is about to spread: doors that face nothing can be pushed open (the abyss is outside), so they unlock and come into
        /// play like any door. The next <see cref="Refresh"/> locks them again where they still face nothing.
        /// </summary>
        public static void UnsealAll(RoomMap map)
        {
            foreach (Room room in map.Rooms)
            {
                foreach (RoomEdge edge in room.Edges)
                {
                    if (edge == null || edge.Door == null || !edge.Door.IsSealed)
                    {
                        continue;
                    }

                    edge.Door.SetSealed(false);
                    if (!map.Doors.Contains(edge.Door))
                    {
                        map.Doors.Add(edge.Door);
                    }

                    foreach (IDoorBody body in map.DoorBodies)
                    {
                        edge.Door.AddBody(body);
                    }
                }
            }
        }

        /// <summary>
        /// Sets every edge to what the layout says. A wall that is due comes on at once when <paramref name="wallsNow"/> (a floor being
        /// built), else it is queued for <see cref="CloseWalls"/>; a plug that is on but no longer due goes off at once.
        /// </summary>
        public static void Refresh(RoomMap map, bool wallsNow)
        {
            ArrangedLayout layout = (ArrangedLayout)map.Layout;
            map.Doors.Clear();
            foreach (Room room in map.Rooms)
            {
                RoomId id = RoomMap.ToId(room);
                for (int e = 0; e < 6; e++)
                {
                    RoomEdge edge = room.Edges[e];
                    if (edge == null || edge.IsExit)
                    {
                        continue;
                    }

                    ResolvedEdge resolved = layout.Edges(id)[e];
                    bool plugDue = resolved.State == EdgeState.Wall;
                    bool shown = edge.Door != null && (resolved.State == EdgeState.Sealed || (resolved.State == EdgeState.Open && resolved.HostsDoor));
                    bool plugOn = edge.PlugOn;
                    if (plugDue && !plugOn && edge.Plug != null)
                    {
                        if (wallsNow)
                        {
                            plugOn = true;
                        }
                        else if (!map.PendingPlugs.Exists(p => p.Edge == edge) && !map.IsClosing(edge))
                        {
                            map.PendingPlugs.Add(new PendingPlug(room, edge));
                        }
                    }
                    else if (!plugDue)
                    {
                        plugOn = false;
                        map.PendingPlugs.RemoveAll(p => p.Edge == edge);
                        map.PlugCloser?.Remove(edge);
                    }

                    edge.SetState(plugOn, shown);
                    if (edge.Door == null)
                    {
                        continue;
                    }

                    bool sealedShut = resolved.State == EdgeState.Sealed;
                    edge.Door.Reassign(id, resolved.Across ?? id);
                    edge.Door.SetSealed(sealedShut);
                    if (shown && !sealedShut)
                    {
                        map.Doors.Add(edge.Door);
                        foreach (IDoorBody body in map.DoorBodies)
                        {
                            edge.Door.AddBody(body);
                        }
                    }
                }
            }

            foreach (Room room in map.Rooms)
            {
                room.Neighbors.Clear();
            }

            foreach (Room room in map.Rooms)
            {
                foreach (RoomId neighbor in layout.Neighbors(RoomMap.ToId(room)))
                {
                    room.Connect(map.Get(neighbor));
                }
            }

            Physics.SyncTransforms();
        }
    }

    /// <summary>A wall that is due to come back: the room it belongs to and the edge.</summary>
    public readonly struct PendingPlug
    {
        public PendingPlug(Room room, RoomEdge edge)
        {
            Room = room;
            Edge = edge;
        }

        public Room Room { get; }
        public RoomEdge Edge { get; }
    }

    /// <summary>Brings returning wall plugs on once nothing stands in them, carrying out whoever does (see <see cref="RoomEdgeApplier"/>).</summary>
    public sealed class PlugCloser : MonoBehaviour
    {
        private readonly List<PendingPlug> closing = new List<PendingPlug>();
        private RoomMap map;
        private static readonly Collider[] hits = new Collider[64];
        private static readonly HashSet<Rigidbody> inside = new HashSet<Rigidbody>();

        public void Setup(RoomMap roomMap) => map = roomMap;

        public bool IsClosing(RoomEdge edge) => closing.Exists(p => p.Edge == edge);

        public void Add(PendingPlug plug)
        {
            if (!IsClosing(plug.Edge))
            {
                closing.Add(plug);
            }
        }

        public void Remove(RoomEdge edge) => closing.RemoveAll(p => p.Edge == edge);

        private void FixedUpdate()
        {
            for (int i = closing.Count - 1; i >= 0; i--)
            {
                RoomEdge edge = closing[i].Edge;
                if (edge.Plug == null)
                {
                    closing.RemoveAt(i);
                    continue;
                }

                BoxCollider box = edge.Plug.GetComponent<BoxCollider>();
                Transform t = edge.Plug.transform;
                Vector3 centre = t.TransformPoint(box.center);
                Vector3 half = Vector3.Scale(box.size, t.lossyScale) * 0.5f + Vector3.one * 0.02f;
                int count = Physics.OverlapBoxNonAlloc(centre, half, hits, t.rotation, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
                inside.Clear();
                for (int h = 0; h < count; h++)
                {
                    Rigidbody body = hits[h].attachedRigidbody;
                    if (body != null && !body.isKinematic && !hits[h].isTrigger)
                    {
                        inside.Add(body);
                    }
                }

                if (inside.Count == 0)
                {
                    edge.SetState(true, edge.DoorShown);
                    closing.RemoveAt(i);
                    Physics.SyncTransforms();
                    continue;
                }

                // Out of the plug along the edge's normal, to the side the body's middle is on.
                Vector3 outward = t.forward;
                outward.y = 0f;
                outward.Normalize();
                foreach (Rigidbody body in inside)
                {
                    // Out of the plug into the room the body is in: inward (away from the edge) if that is the plug's own room, else the
                    // other way. Both plugs of one edge send it the same way, so it is never held between them.
                    Room mine = map != null ? map.Nearest(body.position) : null;
                    float side = mine == closing[i].Room ? -1f : 1f;
                    body.position += outward * (side * RoomEdgeApplier.PlugClearSpeed * Time.fixedDeltaTime);
                }

                Physics.SyncTransforms();
            }
        }
    }
}
