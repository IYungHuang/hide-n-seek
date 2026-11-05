using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// Where each room is now: its cell and how many 60 degree steps it has been turned (moving rooms, D-080). A <see cref="RoomId"/>
    /// only says which room it is; it starts on the cell of the same coordinates, turned 0 times. Turn +1 moves every one of the
    /// room's own edges to the next world edge (edge index + 1), so local edge <c>l</c> faces world edge <c>(l + turn) % 6</c>.
    /// </summary>
    public sealed class FloorArrangement
    {
        private readonly List<RoomId> rooms;
        private readonly Dictionary<RoomId, HexCell> cells = new Dictionary<RoomId, HexCell>();
        private readonly Dictionary<RoomId, int> turns = new Dictionary<RoomId, int>();
        private readonly Dictionary<HexCell, RoomId> occupant = new Dictionary<HexCell, RoomId>();
        private readonly List<HexCell> initialCells = new List<HexCell>();
        private readonly HashSet<HexCell> slots = new HashSet<HexCell>();

        /// <summary>A floor whose only cells are the ones its rooms start on (no holes).</summary>
        public FloorArrangement(IEnumerable<RoomId> roomIds)
            : this(roomIds, 0, 0)
        {
        }

        /// <summary>
        /// A floor on a <paramref name="gridWidth"/> x <paramref name="gridHeight"/> grid: those cells (and no others) can hold a room,
        /// so the carved-out holes are the empty cells rooms can slide into and the floor cannot drift or grow over several moves.
        /// </summary>
        public FloorArrangement(IEnumerable<RoomId> roomIds, int gridWidth, int gridHeight)
        {
            rooms = new List<RoomId>(roomIds);
            foreach (RoomId room in rooms)
            {
                HexCell cell = HexCell.Of(room);
                cells[room] = cell;
                turns[room] = 0;
                occupant[cell] = room;
                initialCells.Add(cell);
                slots.Add(cell);
            }

            for (int r = 0; r < gridHeight; r++)
            {
                for (int q = 0; q < gridWidth; q++)
                {
                    slots.Add(new HexCell(q, r));
                }
            }
        }

        /// <summary>The cells the rooms started on, in room order.</summary>
        public IReadOnlyList<HexCell> InitialCells => initialCells;

        /// <summary>Whether a room may stand on <paramref name="cell"/>: a cell of the floor's own grid.</summary>
        public bool IsSlot(HexCell cell) => slots.Contains(cell);

        /// <summary>The cells of the floor's own grid, in no particular order.</summary>
        public IEnumerable<HexCell> Slots => slots;

        /// <summary>The rooms, in the order they were given (the order the rest of the rules walk them in).</summary>
        public IReadOnlyList<RoomId> Rooms => rooms;

        public bool Contains(RoomId room) => cells.ContainsKey(room);

        public HexCell CellOf(RoomId room) => cells[room];

        public int TurnOf(RoomId room) => turns[room];

        public bool TryRoomAt(HexCell cell, out RoomId room) => occupant.TryGetValue(cell, out room);

        /// <summary>The world edge the room's own edge <paramref name="localEdge"/> faces now.</summary>
        public int WorldEdge(RoomId room, int localEdge) => ((localEdge + turns[room]) % 6 + 6) % 6;

        /// <summary>The room's own edge that faces world edge <paramref name="worldEdge"/> now.</summary>
        public int LocalEdge(RoomId room, int worldEdge) => ((worldEdge - turns[room]) % 6 + 6) % 6;

        /// <summary>Puts <paramref name="room"/> on <paramref name="cell"/> turned <paramref name="turn"/> steps. Throws when another room stands there.</summary>
        public void Place(RoomId room, HexCell cell, int turn)
        {
            if (occupant.TryGetValue(cell, out RoomId other) && other != room)
            {
                throw new InvalidOperationException("Rooms " + other + " and " + room + " cannot share cell " + cell);
            }

            if (occupant.TryGetValue(cells[room], out RoomId here) && here == room)
            {
                occupant.Remove(cells[room]);
            }

            cells[room] = cell;
            turns[room] = ((turn % 6) + 6) % 6;
            occupant[cell] = room;
        }

        /// <summary>
        /// Moves several rooms at once, so a ring (each room stepping into the cell the next one leaves) never has two on a cell
        /// halfway. Throws when two end on one cell or one ends on a cell a room that stays occupies.
        /// </summary>
        public void PlaceAll(IReadOnlyList<(RoomId Room, HexCell Cell, int Turn)> placements)
        {
            foreach ((RoomId room, _, _) in placements)
            {
                occupant.Remove(cells[room]);
            }

            foreach ((RoomId room, HexCell cell, int turn) in placements)
            {
                if (occupant.TryGetValue(cell, out RoomId other))
                {
                    throw new InvalidOperationException("Rooms " + other + " and " + room + " cannot share cell " + cell);
                }

                cells[room] = cell;
                turns[room] = ((turn % 6) + 6) % 6;
                occupant[cell] = room;
            }
        }

        public FloorArrangement Clone()
        {
            FloorArrangement copy = new FloorArrangement(rooms);
            copy.slots.Clear();
            foreach (HexCell slot in slots)
            {
                copy.slots.Add(slot);
            }

            copy.occupant.Clear();
            foreach (RoomId room in rooms)
            {
                copy.cells[room] = cells[room];
                copy.turns[room] = turns[room];
                copy.occupant[cells[room]] = room;
            }

            return copy;
        }
    }
}
