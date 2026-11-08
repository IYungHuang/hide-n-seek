using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// Whether a floor can be walked to its exit after rooms have moved, and the doors to open when it cannot. Only the player's
    /// way is judged (the oni may not be able to follow). A door counts as a way according to its kind: swing doors and roll-up grates
    /// both ways, a hole (where a turnstile fell) both ways, a turnstile only from the room that hosts it, a bulkhead door not while it is
    /// locked (a jammed one is a way).
    /// </summary>
    public static class ArrangementConnectivity
    {
        /// <summary>Whether someone in <paramref name="from"/> can walk through <paramref name="edge"/> (an edge of that room).</summary>
        public static bool CanWalk(RoomDoors doors, ResolvedEdge edge)
        {
            if (edge.State == EdgeState.Wall && edge.Across.HasValue)
            {
                // A cracked wall (D-082) is a way for the player, who can kick it down; an exit gate's wall is never one.
                return (doors.Cracked(edge.Room, edge.LocalEdge) || doors.Cracked(edge.Across.Value, edge.AcrossLocalEdge))
                       && doors[edge.Room, edge.LocalEdge] != EdgeDoorKind.Exit && doors[edge.Across.Value, edge.AcrossLocalEdge] != EdgeDoorKind.Exit;
            }

            if (edge.State != EdgeState.Open)
            {
                return false;
            }

            RoomId host = edge.HostsDoor ? edge.Room : edge.Across.Value;
            int hostEdge = edge.HostsDoor ? edge.LocalEdge : edge.AcrossLocalEdge;
            switch (doors[host, hostEdge])
            {
                case EdgeDoorKind.Swing:
                case EdgeDoorKind.Rollup:
                case EdgeDoorKind.Hole:
                    return true;
                case EdgeDoorKind.Turnstile:
                    return edge.HostsDoor;
                case EdgeDoorKind.Bulkhead:
                    return !doors.Locked(host, hostEdge) || doors.StuckOpen(host, hostEdge);
                default:
                    return false;
            }
        }

        /// <summary>Every room from which the exit room can be reached on foot (the exit room itself included).</summary>
        public static HashSet<RoomId> RoomsThatReach(ArrangedLayout layout, RoomDoors doors, RoomId exitRoom)
        {
            HashSet<RoomId> reaching = new HashSet<RoomId> { exitRoom };
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (RoomId room in layout.Rooms)
                {
                    if (reaching.Contains(room))
                    {
                        continue;
                    }

                    IReadOnlyList<ResolvedEdge> edges = layout.Edges(room);
                    for (int local = 0; local < 6; local++)
                    {
                        if (edges[local].Across.HasValue && reaching.Contains(edges[local].Across.Value) && CanWalk(doors, edges[local]))
                        {
                            reaching.Add(room);
                            grew = true;
                            break;
                        }
                    }
                }
            }

            return reaching;
        }

        /// <summary>
        /// Opens new ordinary swing doors until every room reaches <paramref name="exitRoom"/>; returns the doors it opened (written into
        /// <paramref name="doors"/>, and <paramref name="layout"/> refreshed). Rooms are tried in layout order and edges 0..5, the
        /// choice among them is the random source's.
        /// <para>
        /// First choice: a wall (or an edge whose door stops that way) between a room that cannot reach the exit and one that can,
        /// opened with a swing door on the stranded room's side. Where the door that stops the way is on the other side (a turnstile
        /// the wrong way round, a locked bulkhead door, or the neighbouring room's door being the one the edge uses) and a new door
        /// would not be the one the edge uses, that stopping door is broken instead (D-081): a turnstile becomes a <see cref="EdgeDoorKind.Hole"/>
        /// (it fell), a bulkhead door is unlocked and stuck open. Those are not in the returned list, which holds only the doors it built.
        /// The list is shorter than needed only when the rooms do not touch in one piece.
        /// </para>
        /// <para>
        /// With <paramref name="crackInsteadOfDoor"/> (a floor that moves, D-082) the first choice marks the wall cracked
        /// (<see cref="RoomDoors.SetCracked"/>) instead of building a door, so the returned list is empty; breaking the door that stops a way is unchanged.
        /// </para>
        /// </summary>
        public static IReadOnlyList<(RoomId Room, int LocalEdge)> Repair(ArrangedLayout layout, RoomDoors doors, RoomId exitRoom, IRandom random, bool crackInsteadOfDoor = false)
        {
            List<(RoomId Room, int LocalEdge)> opened = new List<(RoomId, int)>();
            for (int guard = 0; guard < layout.Rooms.Count * 6 + 1; guard++)
            {
                HashSet<RoomId> reaching = RoomsThatReach(layout, doors, exitRoom);
                if (reaching.Count >= layout.Rooms.Count)
                {
                    break;
                }

                // Everything between a stranded room and one that reaches the exit that does not already work for the stranded room.
                List<(RoomId Room, int LocalEdge)> fresh = new List<(RoomId, int)>();
                List<(RoomId Room, int LocalEdge)> convert = new List<(RoomId, int)>();
                foreach (RoomId room in layout.Rooms)
                {
                    if (reaching.Contains(room))
                    {
                        continue;
                    }

                    IReadOnlyList<ResolvedEdge> edges = layout.Edges(room);
                    for (int local = 0; local < 6; local++)
                    {
                        ResolvedEdge edge = edges[local];
                        if (!edge.Across.HasValue || !reaching.Contains(edge.Across.Value) || CanWalk(doors, edge))
                        {
                            continue;
                        }

                        if (doors[room, local] == EdgeDoorKind.None && edge.State != EdgeState.FacesNothing)
                        {
                            fresh.Add((room, local));
                        }
                        else if (edge.State == EdgeState.Open)
                        {
                            convert.Add(edge.HostsDoor ? (room, local) : (edge.Across.Value, edge.AcrossLocalEdge));
                        }
                    }
                }

                bool done = false;
                while (!done && fresh.Count > 0)
                {
                    int pick = random.NextInt(fresh.Count);
                    (RoomId room, int local) = fresh[pick];
                    fresh.RemoveAt(pick);
                    if (crackInsteadOfDoor)
                    {
                        doors.SetCracked(room, local, true);
                    }
                    else
                    {
                        doors[room, local] = EdgeDoorKind.Swing;
                    }

                    layout.Refresh();
                    if (CanWalk(doors, layout.Edges(room)[local]))
                    {
                        if (!crackInsteadOfDoor)
                        {
                            opened.Add((room, local));
                        }

                        done = true;
                    }
                    else
                    {
                        // The neighbour's door is the one this edge uses and it does not let this room through: not this edge.
                        if (crackInsteadOfDoor)
                        {
                            doors.SetCracked(room, local, false);
                        }
                        else
                        {
                            doors[room, local] = EdgeDoorKind.None;
                        }

                        layout.Refresh();
                        convert.Add(layout.Edges(room)[local].HostsDoor ? (room, local) : (layout.Edges(room)[local].Across.Value, layout.Edges(room)[local].AcrossLocalEdge));
                    }
                }

                while (!done && convert.Count > 0)
                {
                    int pick = random.NextInt(convert.Count);
                    (RoomId room, int local) = convert[pick];
                    convert.RemoveAt(pick);
                    if (doors[room, local] == EdgeDoorKind.Bulkhead)
                    {
                        doors.SetStuckOpen(room, local, true);
                    }
                    else
                    {
                        doors[room, local] = EdgeDoorKind.Hole;
                    }

                    doors.SetLocked(room, local, false);
                    layout.Refresh();
                    done = true;
                }

                if (!done)
                {
                    break;
                }
            }

            return opened;
        }
    }
}
