using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Makes the rooms' walls and doors match what the layout says (moving rooms, D-080): after rooms have changed cells or turned,
    /// each edge is a wall, an opening with one room's door in use, or a door that faces nothing (and opens onto the abyss).
    /// <para>
    /// On a floor that moves rooms nothing blinks (D-081). The wall piece of an edge is two panels that slide apart into the walls
    /// beside the opening (<see cref="RoomEdgePanels"/>); a swing door that is not the one its edge uses has slid its leaves into the
    /// wall (<see cref="Door.Withdraw"/>), and slides them out when it is. An opening opens, and a door comes into play, as soon as
    /// the layout says so; a wall that is due waits until <see cref="CloseWalls"/> is called, which the director does when the
    /// rooms have docked. A door that has slid away leaves its frame in place until then (<see cref="HideSpentFrames"/>): while the rooms are
    /// apart each room has a frame of its own, and the two lie exactly on one another when they touch. Special doors (turnstile, grate,
    /// bulkhead door) are switched on and off at once.
    /// </para>
    /// </summary>
    public static class RoomEdgeApplier
    {
        /// <summary>
        /// Applies the layout (already refreshed) and opens <paramref name="newDoors"/> (rooms and own edges; from
        /// <see cref="ArrangementConnectivity.Repair"/>, which only ever builds ordinary doors): an edge with no door gets a swing door
        /// and frame, built as it stands now.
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

                if (room.Edges[local].Door == null)
                {
                    map.EdgeDoorBuilder(room, local, EdgeDoorKind.Swing);
                }
            }

            Refresh(map, false);
        }

        /// <summary>
        /// Makes the doors match what a move did to them (<see cref="DoorFates"/>, already written into the map's <see cref="RoomDoors"/>):
        /// a turnstile that is a hole now falls (out of the room, into the abyss, when its edge faces nothing), a grate or bulkhead door that
        /// is stuck open jams (an open one that was never cycled, or one that is not in play, is simply left open). Only doors in play
        /// are shown doing it.
        /// </summary>
        public static void ApplyFates(RoomMap map)
        {
            ArrangedLayout layout = (ArrangedLayout)map.Layout;
            layout.Refresh();
            foreach (Room room in map.Rooms)
            {
                RoomId id = RoomMap.ToId(room);
                for (int e = 0; e < 6; e++)
                {
                    RoomEdge edge = room.Edges[e];
                    if (edge == null || edge.Door == null)
                    {
                        continue;
                    }

                    Door door = edge.Door;
                    EdgeDoorKind kind = map.RoomDoors[id, e];
                    if (kind == EdgeDoorKind.Hole && door.Kind == DoorKind.TurnstileGate && !door.IsCollapsed)
                    {
                        if (edge.DoorShown)
                        {
                            door.Collapse(layout.Edges(id)[e].State == EdgeState.FacesNothing);
                        }
                    }
                    else if ((kind == EdgeDoorKind.Rollup || kind == EdgeDoorKind.Bulkhead) && map.RoomDoors.StuckOpen(id, e) && !door.IsStuckOpen)
                    {
                        if (edge.DoorShown)
                        {
                            door.JamOpen();
                        }
                        else
                        {
                            door.SetStuckOpenNow();
                        }
                    }
                }
            }

            Refresh(map, false);
        }

        /// <summary>The rooms have closed up: the walls that are due close (each stops short of anybody in its way and goes on when they have left).</summary>
        public static void CloseWalls(RoomMap map)
        {
            foreach (Room room in map.Rooms)
            {
                for (int e = 0; e < 6; e++)
                {
                    RoomEdgePanels panels = room.Edges[e]?.Panels;
                    if (panels != null && panels.ShutDue)
                    {
                        panels.ShutDue = false;
                        panels.Close();
                    }
                }
            }
        }

        /// <summary>The rooms are about to part: each door that has slid into the wall shows its frame again (it lies exactly on the neighbour's, so nothing seems to appear).</summary>
        public static void ShowLosingFrames(RoomMap map)
        {
            ArrangedLayout layout = (ArrangedLayout)map.Layout;
            foreach (Room room in map.Rooms)
            {
                RoomId id = RoomMap.ToId(room);
                for (int e = 0; e < 6; e++)
                {
                    RoomEdge edge = room.Edges[e];
                    if (edge != null && edge.Door != null && !edge.FrameShown && layout.Edges(id)[e].State == EdgeState.Open)
                    {
                        edge.SetFrameShown(true);
                    }
                }
            }
        }

        /// <summary>The rooms have docked: a door that is not in play leaves no frame behind (the other room's frame is where it was).</summary>
        public static void HideSpentFrames(RoomMap map)
        {
            foreach (Room room in map.Rooms)
            {
                for (int e = 0; e < 6; e++)
                {
                    RoomEdge edge = room.Edges[e];
                    if (edge != null && edge.Door != null && !edge.DoorShown)
                    {
                        edge.SetFrameShown(false);
                    }
                }
            }
        }

        /// <summary>
        /// Sets every edge to what the layout says. With <paramref name="wallsNow"/> (a floor being built or put back) everything is where it
        /// belongs at once; otherwise openings open and doors slide in or out now, and a wall that is due is left for <see cref="CloseWalls"/>.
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
                    bool inPlay = edge.Door != null && (resolved.State == EdgeState.FacesNothing || (resolved.State == EdgeState.Open && resolved.HostsDoor));
                    if (edge.Panels != null)
                    {
                        if (wallsNow)
                        {
                            edge.Panels.ShutDue = false;
                            edge.Panels.Snap(!plugDue);
                        }
                        else if (plugDue)
                        {
                            edge.Panels.ShutDue = !edge.Panels.TargetShut;
                        }
                        else
                        {
                            edge.Panels.ShutDue = false;
                            edge.Panels.Open();
                        }

                        if (edge.Door != null)
                        {
                            if (edge.Door.Kind == DoorKind.StandardSwing)
                            {
                                if (wallsNow)
                                {
                                    edge.Door.SnapWithdrawn(!inPlay);
                                }
                                else if (inPlay)
                                {
                                    edge.Door.Restore();
                                }
                                else
                                {
                                    edge.Door.Withdraw();
                                }

                                // A frame comes with its door at once; it stays after the door has slid away until the rooms dock.
                                if (wallsNow || inPlay)
                                {
                                    edge.SetFrameShown(inPlay);
                                }
                            }
                            else
                            {
                                edge.Door.SetShown(inPlay);
                                edge.SetFrameShown(inPlay);
                            }
                        }
                    }
                    else
                    {
                        // A floor that stays still: one block of wall and a door that are switched.
                        edge.SetState(plugDue, inPlay);
                    }

                    if (edge.Door == null)
                    {
                        continue;
                    }

                    edge.Door.Reassign(id, resolved.Across ?? id);
                    if (inPlay)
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
}
