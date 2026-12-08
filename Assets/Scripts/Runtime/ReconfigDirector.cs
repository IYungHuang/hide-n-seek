using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Runs a floor's reconfiguration (moving rooms, D-075): the clock is Core <see cref="ReconfigSchedule"/>, ticked only while the
    /// simulation runs (pause, the map preview and a finished round freeze it, and the warning and the move are not counted in the
    /// time between). While the rooms are moving every room is moved by the same rule: away from the middle of the floor (the mean
    /// of the rooms that exist, so a floor with carved-out cells spreads evenly too) by <see cref="ReconfigRules.SpreadGap"/> /
    /// <see cref="ReconfigRules.RoomWidth"/> times its distance from it, so two rooms that touch end <see cref="ReconfigRules.SpreadGap"/>
    /// apart along the line between them. The doors are not locked; what is outside is the abyss.
    /// <para>
    /// While the floor is apart (<see cref="ReconfigPhase.Swapping"/>) the rooms the planner chose (<see cref="ReconfigPlanner"/>) travel
    /// to their new cells, turning on the way; at the start of the close the arrangement is committed, the layout recomputed, the way
    /// to the exit repaired and the walls and doors set to match (<see cref="RoomEdgeApplier"/>); the walls come on when the close ends.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class ReconfigDirector : MonoBehaviour
    {
        private readonly List<RoomPlatform> platforms = new List<RoomPlatform>();
        private ReconfigSchedule schedule;
        private int floor;
        private Vector3 middle;
        private ReconfigPhase lastPhase;
        private float nextShakeAt;
        private float lastSpread;
        private RoomMap map;
        private ulong floorSeed;
        private RoomId exitRoom;
        private int exitLocalEdge = -1;
        private IReadOnlyList<RoomMove> moves = new RoomMove[0];
        private IReadOnlyList<(RoomId Room, int LocalEdge)> repairs = new (RoomId, int)[0];

        // The doors the current move works on (D-081): the turnstiles that will fall, the grates and bulkhead doors the alarm opened.
        private IReadOnlyList<(RoomId Room, int LocalEdge)> falling = new (RoomId, int)[0];
        private readonly List<(RoomId Room, int LocalEdge)> cycled = new List<(RoomId, int)>();
        private int moveIndex;

        /// <summary>How the floor stood when it was built: a reset puts it back.</summary>
        public FloorArrangement FirstArrangement { get; private set; }

        private RoomDoors firstDoors;

        /// <summary>The rooms the current move carries (empty outside a move).</summary>
        public IReadOnlyList<RoomMove> CurrentMoves => moves;

        public static ReconfigDirector Create(Transform parent, int floorNumber, RoomMap map, ulong seed)
        {
            GameObject host = new GameObject("ReconfigDirector");
            host.transform.SetParent(parent, false);
            ReconfigDirector director = host.AddComponent<ReconfigDirector>();
            director.floor = floorNumber;
            director.map = map;
            director.floorSeed = seed;
            Vector3 sum = Vector3.zero;
            foreach (Room room in map.Rooms)
            {
                if (room.Platform != null)
                {
                    director.platforms.Add(room.Platform);
                    sum += room.Platform.Home;
                }

                for (int e = 0; e < 6; e++)
                {
                    if (room.Edges[e] != null && room.Edges[e].IsExit)
                    {
                        director.exitLocalEdge = e;
                    }
                }
            }

            // The room with the exit gate. Its gate is on one of its edges, facing the outside, or (when no edge faces the outside) in the
            // middle of the room, which then has no facing to keep and may go anywhere.
            director.exitRoom = ExitGate.Instance != null && ExitGate.Instance.ExitRoom != null ? RoomMap.ToId(ExitGate.Instance.ExitRoom) : default;

            director.middle = director.platforms.Count > 0 ? sum / director.platforms.Count : Vector3.zero;
            director.schedule = new ReconfigSchedule(floorNumber);
            director.lastPhase = director.schedule.Phase;
            director.FirstArrangement = map.Arrangement.Clone();
            director.firstDoors = map.RoomDoors.Clone();
            return director;
        }

        /// <summary>
        /// A room now stands, closed up, on <paramref name="cell"/> turned <paramref name="turn"/> steps from the way it was built
        /// (the position is the cell's, the rotation Unity's yaw -60 degrees a step): that is its home from here on, at rest.
        /// </summary>
        public static void Settle(Room room, HexCell cell, int turn)
        {
            (float x, float z) = HexGeometry.CellCenter(cell);
            room.Cell = cell;
            room.Turn = ((turn % 6) + 6) % 6;
            if (room.Platform != null)
            {
                room.Platform.SetHome(new Vector3(x, room.Platform.Home.y, z), Quaternion.Euler(0f, -60f * room.Turn, 0f));
            }
        }

        public ReconfigPhase Phase => schedule.Phase;

        public bool IsMoving => schedule.IsMoving;

        /// <summary>The rooms are not all where they belong (anything between the start of the spread and the end of the close).</summary>
        public bool IsApart => schedule.IsApart;

        /// <summary>0 = rooms touch, 1 = fully apart.</summary>
        public float Spread01 => schedule.Spread01;

        /// <summary>Moves that have closed again on this floor.</summary>
        public int Done => schedule.Done;

        /// <summary>Test hook and debug key: jump straight to the warning of the next move.</summary>
        public void TriggerNow() => schedule.TriggerNow();

        /// <summary>
        /// The round restarts or the floor changes: every room back on its first cell and turn at rest, the doors as they were built
        /// (a door a repair opened is gone, a special door it replaced is back), the walls as that arrangement says, the clock from the start.
        /// </summary>
        public void ResetFloor()
        {
            moves = new RoomMove[0];
            repairs = new (RoomId, int)[0];
            falling = new (RoomId, int)[0];
            cycled.Clear();
            ClearCracks();
            map.RoomDoors.CopyFrom(firstDoors);
            List<(RoomId, HexCell, int)> back = new List<(RoomId, HexCell, int)>();
            foreach (RoomId id in FirstArrangement.Rooms)
            {
                back.Add((id, FirstArrangement.CellOf(id), FirstArrangement.TurnOf(id)));
            }

            map.Arrangement.PlaceAll(back);
            foreach ((RoomId id, HexCell cell, int turn) in back)
            {
                Room room = map.Get(id);
                Settle(room, cell, turn);
                for (int e = 0; e < 6; e++)
                {
                    RoomEdge edge = room.Edges[e];
                    if (edge == null)
                    {
                        continue;
                    }

                    // A door a repair opened is gone with its frame.
                    if (edge.DoorBuiltLater && edge.Door != null)
                    {
                        Destroy(edge.Door.gameObject);
                        edge.Door = null;
                        edge.DoorBuiltLater = false;
                        foreach (GameObject part in edge.FrameParts)
                        {
                            Destroy(part);
                        }

                        edge.FrameParts.Clear();
                    }
                }
            }

            ((ArrangedLayout)map.Layout).Refresh();
            RoomEdgeApplier.Refresh(map, true);
            ResetDoorFates();
            // The fixed blocks and low passages were filed where the last move left them: back with their rooms.
            map.RebuildAfterMove();
            schedule = new ReconfigSchedule(floor);
            lastPhase = schedule.Phase;
            lastSpread = 0f;
            SetMovingSound(false);
        }

        /// <summary>Every grate, bulkhead door and turnstile as the floor began: shut or broken open as it was dealt, wrecks gone, the turnstiles that began down lying down.</summary>
        private void ResetDoorFates()
        {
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

                    edge.Door.ResetCollapse();
                    edge.Door.ResetCycle(firstDoors.StuckOpen(id, e));
                    if (firstDoors[id, e] == EdgeDoorKind.Hole && edge.DoorShown)
                    {
                        edge.Door.LayDown();
                    }
                }
            }
        }

        private void FixedUpdate()
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || !game.IsSimulationRunning)
            {
                SetMovingSound(false);
                return;
            }

            schedule.Tick(Time.fixedDeltaTime);
            ReconfigPhase phase = schedule.Phase;
            if (phase != lastPhase)
            {
                OnPhaseChanged(game, lastPhase, phase);
                lastPhase = phase;
            }

            // Rooms at home are left alone (nothing else is told where they stand); once apart it sets them every step until home.
            float spread = schedule.Spread01;
            if (spread > 0f || lastSpread > 0f)
            {
                ApplySpread(spread);
                if (phase == ReconfigPhase.Swapping)
                {
                    ApplyMoves(ReconfigRules.Travel01(ReconfigRules.SwapSeconds - schedule.Remaining, ReconfigRules.SwapSeconds));
                }
            }

            lastSpread = spread;
            SetMovingSound(schedule.IsMoving || (phase == ReconfigPhase.Swapping && moves.Count > 0));
            ShakeViews(game, phase);
        }

        private void ApplySpread(float spread01)
        {
            float scale = ReconfigRules.SpreadGap / ReconfigRules.RoomWidth * spread01;
            foreach (RoomPlatform platform in platforms)
            {
                if (platform == null)
                {
                    continue;
                }

                Vector3 away = platform.Home - middle;
                away.y = 0f;
                platform.MoveTo(away * scale);
            }
        }

        /// <summary>The rooms that change place are <paramref name="travel01"/> of the way along theirs (the others stay where the spread put them).</summary>
        private void ApplyMoves(float travel01)
        {
            (float X, float Z) mid = ReconfigPlanner.Middle(map.Arrangement);
            foreach (RoomMove move in moves)
            {
                RoomPlatform platform = map.Get(move.Room).Platform;
                (float x, float z, float yaw) = ReconfigPlanner.PoseAt(move, travel01, cell => ReconfigPlanner.SpreadPlace(cell, mid));
                // The turn is measured from the room's home turn, which is the one it started the move with.
                platform.MoveTo(new Vector3(x - platform.Home.x, 0f, z - platform.Home.z), yaw + 60f * move.FromTurn);
            }
        }

        private HashSet<RoomId> RoomsThatCannotTurn()
        {
            // A low passage's data and cells are measured along the world axes: its room moves, it does not turn.
            HashSet<RoomId> still = new HashSet<RoomId>();
            foreach (PassageInfo passage in map.Passages)
            {
                still.Add(RoomMap.ToId(map.Nearest(new Vector3(passage.CenterX, 0f, passage.CenterZ))));
            }

            return still;
        }

        /// <summary>Start of the spread: decides who changes place in this move.</summary>
        private void BeginMove()
        {
            moveIndex = schedule.Done;
            moves = ReconfigPlanner.Plan(map.Arrangement, exitRoom, exitLocalEdge, RoomsThatCannotTurn(), ReconfigAmount.For(floor),
                SeededRandom.Derive(floorSeed, 0x5E0000UL + (ulong)moveIndex));

            // The doors that will lose their place to a neighbour's have a frame of their own again, lying on that neighbour's frame.
            RoomEdgeApplier.ShowLosingFrames(map);

            // The turnstiles that will fall creak and flash for the whole move; they are the ones that fall (the list is not made again).
            falling = DoorFates.TurnstilesThatWillFall(map.Arrangement, map.RoomDoors, moves);
            foreach ((RoomId room, int local) in falling)
            {
                map.Get(room).Edges[local].Door?.StartCollapseWarning();
            }
        }

        /// <summary>The alarm: every grate and bulkhead door in play that is shut opens by itself (not the ones the player has opened, nor broken ones).</summary>
        private void OpenSpecialDoors()
        {
            cycled.Clear();
            foreach (Room room in map.Rooms.OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                RoomId id = RoomMap.ToId(room);
                for (int e = 0; e < 6; e++)
                {
                    RoomEdge edge = room.Edges[e];
                    if (edge != null && edge.DoorShown && edge.Door.BeginAutoOpen())
                    {
                        cycled.Add((id, e));
                    }
                }
            }
        }

        /// <summary>
        /// The rooms have docked: the fates of the doors (<see cref="DoorFates"/>) are written and shown; what is not broken closes again.
        /// </summary>
        private void SettleDoors()
        {
            ArrangedLayout layout = (ArrangedLayout)map.Layout;
            DoorFates.AfterMove(layout, map.RoomDoors, falling, cycled, floorSeed, moveIndex);
            RoomEdgeApplier.ApplyFates(map);
            foreach ((RoomId room, int local) in cycled)
            {
                RoomEdge edge = map.Get(room).Edges[local];
                if (edge.DoorShown)
                {
                    edge.Door.CloseAfterCycle();
                }
                else
                {
                    // Not in play any more (the other side's door is the one the edge uses): nobody sees it close.
                    edge.Door.ResetCycle(map.RoomDoors.StuckOpen(room, local));
                }
            }

            falling = new (RoomId, int)[0];
            cycled.Clear();
        }

        /// <summary>
        /// Start of the close: the rooms that moved now belong to their new cells (their home moves there, the rooms stay where they are
        /// and close up on it), the way to the exit is repaired where the new neighbours cut it, and the doors and openings are set.
        /// </summary>
        private void CommitMove()
        {
            List<(RoomId, HexCell, int)> placements = new List<(RoomId, HexCell, int)>();
            foreach (RoomMove move in moves)
            {
                placements.Add((move.Room, move.To, move.ToTurn));
            }

            map.Arrangement.PlaceAll(placements);
            foreach (RoomMove move in moves)
            {
                Room room = map.Get(move.Room);
                (float x, float z) = HexGeometry.CellCenter(move.To);
                room.Cell = move.To;
                room.Turn = move.ToTurn;
                room.Platform.Rehome(new Vector3(x, room.Platform.Home.y, z), Quaternion.Euler(0f, -60f * move.ToTurn, 0f));
            }

            ArrangedLayout layout = (ArrangedLayout)map.Layout;
            layout.Refresh();
            // A way the move cut is a cracked wall now, not a new door (D-082); other walls of the floor may crack by chance.
            int cracksBefore = map.RoomDoors.CrackCount;
            repairs = ArrangementConnectivity.Repair(layout, map.RoomDoors, exitRoom, SeededRandom.Derive(floorSeed, 0xA10000UL + (ulong)schedule.Done), true);
            foreach ((RoomId room, int local) in CrackRules.ExtraCracks(layout, map.RoomDoors, SeededRandom.Derive(floorSeed, 0xC40000UL + (ulong)schedule.Done),
                map.RoomDoors.CrackCount - cracksBefore))
            {
                map.RoomDoors.SetCracked(room, local, true);
            }

            SyncCracks();
            RoomEdgeApplier.Apply(map, repairs);
        }

        /// <summary>A <see cref="CrackedWall"/> for every wall the doors mark cracked that has none yet (a crack made while the rooms are apart waits for them to dock).</summary>
        public void SyncCracks()
        {
            bool docked = Phase == ReconfigPhase.Idle;
            foreach (Room room in map.Rooms.OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                RoomId id = RoomMap.ToId(room);
                for (int e = 0; e < 6; e++)
                {
                    if (!map.RoomDoors.Cracked(id, e) || room.Edges[e]?.Panels == null || map.Cracks.Exists(c => c != null && c.Room == room && c.LocalEdge == e))
                    {
                        continue;
                    }

                    CrackedWall.Create(transform, map, room, e, floorSeed, docked);
                }
            }
        }

        private void DockCracks()
        {
            foreach (CrackedWall crack in map.Cracks)
            {
                if (crack != null)
                {
                    crack.Dock();
                }
            }
        }

        private void ClearCracks()
        {
            foreach (CrackedWall crack in map.Cracks.ToArray())
            {
                if (crack != null)
                {
                    Destroy(crack.gameObject);
                }
            }

            map.Cracks.Clear();
            CrackedWall.ClearFallenSigns();
            Rubble.ClearAll();
            RubbleDust.ClearAll();
            foreach (Room room in map.Rooms)
            {
                room.ClearDeadZones();
            }
        }

        /// <summary>The engine leaves a sleeping body where it hangs when the floor moves from under it, so nothing may sleep through a move.</summary>
        private static void WakeEverything()
        {
            foreach (Rigidbody body in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (!body.isKinematic)
                {
                    body.WakeUp();
                }
            }
        }

        private void OnPhaseChanged(GrayboxGame game, ReconfigPhase from, ReconfigPhase to)
        {
            if (game != null && game.Stats != null)
            {
                if (to == ReconfigPhase.Warning)
                {
                    game.Stats.NoteWarning();
                }

                if (from == ReconfigPhase.Warning && to == ReconfigPhase.Spreading)
                {
                    game.Stats.NoteMove();
                }
            }

            if (to == ReconfigPhase.Warning)
            {
                OpenSpecialDoors();
            }

            if (from == ReconfigPhase.Warning && to == ReconfigPhase.Spreading)
            {
                if (game != null)
                {
                    game.CloseLayoutScan();
                }
                BeginMove();
            }

            if (from == ReconfigPhase.Swapping && to == ReconfigPhase.Closing)
            {
                CommitMove();
            }

            if (to == ReconfigPhase.Spreading || to == ReconfigPhase.Closing)
            {
                WakeEverything();
            }

            if (to == ReconfigPhase.Warning)
            {
                GrayboxAudio.Instance?.PlayReconfigAlarm();
            }
            else if ((from == ReconfigPhase.Spreading && to == ReconfigPhase.Swapping) || (from == ReconfigPhase.Closing && to == ReconfigPhase.Idle))
            {
                // The rooms dock: a clunk, the whole view jolts.
                GrayboxAudio.Instance?.PlayRoomDock();
                foreach (PlayerRig rig in game.Players)
                {
                    if (rig != null && rig.Controller != null && rig.IsActive)
                    {
                        rig.Controller.Jolt(0.5f, 0.45f);
                    }
                }

                if (to == ReconfigPhase.Idle)
                {
                    // Home exactly: no creep left from the steps. The rooms are together again: the walls come back.
                    foreach (RoomPlatform platform in platforms)
                    {
                        if (platform != null)
                        {
                            platform.SnapHome();
                        }
                    }

                    RoomId[] movedRooms = new RoomId[moves.Count];
                    for (int i = 0; i < moves.Count; i++)
                    {
                        movedRooms[i] = moves[i].Room;
                    }

                    moves = new RoomMove[0];
                    SettleDoors();
                    RoomEdgeApplier.HideSpentFrames(map);
                    RoomEdgeApplier.CloseWalls(map);
                    DockCracks();
                    // Nobody planned a route during the move; the navigation built from props and walls is read again, and the onis start over.
                    map.RebuildAfterMove();
                    foreach (OniController oni in game.Onis)
                    {
                        if (oni != null)
                        {
                            oni.OnFloorReconfigured(movedRooms);
                        }
                    }
                }
            }
        }

        /// <summary>A faint tremor under the warning, a steady one while the rooms move.</summary>
        private void ShakeViews(GrayboxGame game, ReconfigPhase phase)
        {
            if (phase == ReconfigPhase.Idle || (phase == ReconfigPhase.Swapping && moves.Count == 0) || Time.time < nextShakeAt)
            {
                return;
            }

            nextShakeAt = Time.time + 0.2f;
            float strength = phase == ReconfigPhase.Warning ? 0.12f : 0.3f;
            foreach (PlayerRig rig in game.Players)
            {
                PlayerCameraBob bob = rig != null ? rig.GetComponent<PlayerCameraBob>() : null;
                if (bob != null && rig.IsActive)
                {
                    bob.Shake(strength, 0.35f);
                }
            }
        }

        private bool movingSound;

        private void SetMovingSound(bool on)
        {
            if (on == movingSound)
            {
                return;
            }

            movingSound = on;
            GrayboxAudio.Instance?.SetRoomsMoving(on);
        }

        private void OnDestroy()
        {
            if (movingSound)
            {
                GrayboxAudio.Instance?.SetRoomsMoving(false);
            }
        }
    }
}
