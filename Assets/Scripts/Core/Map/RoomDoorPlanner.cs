using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>Decides which of its six edges each room has a door on (moving rooms, D-080).</summary>
    public static class RoomDoorPlanner
    {
        /// <summary>
        /// Chance that one side of an edge has a door. An edge opens when either side has one, so two sides together are open
        /// 1 - (1 - 0.42)^2 = about two thirds of the time, the density of the maze the generator makes.
        /// </summary>
        public const float DoorChance = 0.42f;

        /// <summary>
        /// Each room rolls each of its six edges alone (the rim included: it may come to face a room later), rooms in the order
        /// given and edges 0..5, so a seed gives the same doors whatever the hash order of anything.
        /// </summary>
        public static RoomDoors Plan(IReadOnlyList<RoomId> rooms, IRandom random)
        {
            RoomDoors doors = new RoomDoors(rooms);
            foreach (RoomId room in rooms)
            {
                for (int edge = 0; edge < 6; edge++)
                {
                    if (random.NextFloat() < DoorChance)
                    {
                        doors[room, edge] = EdgeDoorKind.Swing;
                    }
                }
            }

            return doors;
        }

        /// <summary>
        /// The doors of a maze the generator made (floors 1 and 2, which never move): each open edge has one swing door, on the side
        /// of the room that comes first (the order of <see cref="MazeEdge"/>), so the layout over these doors is the maze.
        /// </summary>
        public static RoomDoors FromTopology(MazeTopology topology)
        {
            RoomDoors doors = new RoomDoors(topology.Rooms);
            foreach (RoomId room in topology.Rooms)
            {
                for (int edge = 0; edge < 6; edge++)
                {
                    (int dq, int dr) = MazeTopology.EdgeOffsets[edge];
                    RoomId neighbor = new RoomId(room.Q + dq, room.R + dr);
                    if (topology.Contains(neighbor) && topology.HasDoor(room, neighbor) && ArrangedLayout.IsLower(room, neighbor))
                    {
                        doors[room, edge] = EdgeDoorKind.Swing;
                    }
                }
            }

            return doors;
        }

        /// <summary>
        /// Rolls a door on every edge of a still floor that faces no room, at the same <see cref="DoorChance"/> as a floor that moves: a door
        /// is no promise of a room behind it, on any floor. The maze's own ways are untouched.
        /// </summary>
        public static void AddRimDoors(RoomDoors doors, MazeTopology topology, IRandom random)
        {
            foreach (RoomId room in topology.Rooms)
            {
                for (int edge = 0; edge < 6; edge++)
                {
                    (int dq, int dr) = MazeTopology.EdgeOffsets[edge];
                    if (!topology.Contains(new RoomId(room.Q + dq, room.R + dr)) && random.NextFloat() < DoorChance)
                    {
                        doors[room, edge] = EdgeDoorKind.Swing;
                    }
                }
            }
        }
    }
}
