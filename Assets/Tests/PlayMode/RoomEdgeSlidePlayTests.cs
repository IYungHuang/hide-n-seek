using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// The wall piece of an edge on a floor that moves rooms is two panels that slide into the walls beside the opening and back, and a
    /// swing door that loses its place slides into the wall as well, its frame staying until the rooms dock (D-081).
    /// </summary>
    public class RoomEdgeSlidePlayTests : GrabArenaTests
    {
        private RoomMap map;
        private PlayerRig player;
        private ScriptedPlayerInput scripted;

        [TearDown]
        public void SlideTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.ArchetypesEnabled = false;
            Time.timeScale = 1f;
        }

        private IEnumerator LoadFloor(int floor, ulong seed, bool breaker = false)
        {
            GrayboxBootstrap.StartFloor = floor;
            GrayboxBootstrap.SeedOverride = seed;
            GrayboxBootstrap.ArchetypesEnabled = breaker;
            yield return Load(1);
            game = GrayboxGame.Instance;
            map = game.Map;
            oni = null;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (oni == null && (!breaker || each.Archetype == OniArchetype.Breaker))
                {
                    oni = each;
                    each.HoldOff(600f);
                }
                else
                {
                    each.gameObject.SetActive(false);
                }
            }

            player = game.Players[0];
            scripted = new ScriptedPlayerInput();
            player.Controller.InputSource = scripted;
            player.Pressure.SetSafeSeconds(100000f);
        }

        private ArrangedLayout Layout => (ArrangedLayout)map.Layout;

        private IEnumerable<(Room Room, int Edge, RoomEdge Slot)> Edges()
        {
            foreach (Room room in map.Rooms.OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                for (int e = 0; e < 6; e++)
                {
                    if (room.Edges[e] != null && !room.Edges[e].IsExit)
                    {
                        yield return (room, e, room.Edges[e]);
                    }
                }
            }
        }

        private IEnumerator WaitForPhase(ReconfigPhase phase, float gameSeconds)
        {
            float start = Time.time;
            while (game.Reconfig.Phase != phase)
            {
                Assert.Less(Time.time - start, gameSeconds, "timed out waiting for " + phase);
                yield return null;
            }
        }

        /// <summary>Starts a move and runs it, at speed, to the first moment of the close (the arrangement is committed, the panels are told).</summary>
        private IEnumerator ToTheStartOfTheClose()
        {
            game.Reconfig.TriggerNow();
            Time.timeScale = 4f;
            yield return WaitForPhase(ReconfigPhase.Closing, 60f);
            Time.timeScale = 1f;
        }

        /// <summary>
        /// The room's number is a clue the player uses, and only these panels carry it on a floor that moves (the user's playtest, 2026-11-08: taking it off them lost nearly every sign).
        /// It shows while the panels are shut; slid into the wall it lay exactly on the wall's face and flickered (the user's recording, 2026-11-07).
        /// </summary>
        [UnityTest]
        public IEnumerator ARoomsSignShowsOnlyWhileItsPanelsAreShut()
        {
            yield return LoadFloor(3, 1UL);
            int shown = 0;
            int hidden = 0;
            RoomEdge any = null;
            foreach (Room room in map.Rooms)
            {
                int inRoom = 0;
                foreach (RoomEdge edge in room.Edges)
                {
                    if (edge?.Panels == null)
                    {
                        continue;
                    }

                    foreach (Renderer each in edge.Plug.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!each.name.StartsWith("Decal_"))
                        {
                            continue;
                        }

                        any = edge;
                        Assert.AreEqual(edge.Panels.Progress <= 0f, each.enabled, "only while shut");
                        shown += each.enabled ? 1 : 0;
                        hidden += each.enabled ? 0 : 1;
                        inRoom += each.enabled ? 1 : 0;
                    }
                }

                Assert.Greater(inRoom, 0, $"room {room.Coord} shows its number somewhere");
            }

            Debug.Log($"SIGNS shown {shown} hidden {hidden}");
            Assert.Greater(hidden, 0, "setup: some edges are open");
            Renderer sign = System.Array.Find(any.Plug.GetComponentsInChildren<Renderer>(true), r => r.name.StartsWith("Decal_"));
            any.Panels.Snap(true);
            Assert.IsFalse(sign.enabled, "slid away: hidden");
            any.Panels.Snap(false);
            Assert.IsTrue(sign.enabled, "shut again: shown");
        }

        [UnityTest]
        public IEnumerator TheFloorStartsWithWallsInPlaceWithNoAnimation()
        {
            yield return LoadFloor(3, 5UL);
            foreach ((Room room, int e, RoomEdge slot) in Edges())
            {
                ResolvedEdge resolved = Layout.Edges(RoomMap.ToId(room))[e];
                Assert.IsNotNull(slot.Panels, room.Coord + " edge " + e);
                bool wall = resolved.State == EdgeState.Wall;
                Assert.AreEqual(wall ? 0f : 1f, slot.Panels.Progress, "on the first frame, " + room.Coord + " edge " + e);
                Assert.IsFalse(slot.Panels.IsMoving);
                if (slot.Door != null && slot.Door.Kind == DoorKind.StandardSwing)
                {
                    bool inPlay = resolved.State == EdgeState.FacesNothing || (resolved.State == EdgeState.Open && resolved.HostsDoor);
                    Assert.AreEqual(!inPlay, slot.Door.IsWithdrawn, room.Coord + " edge " + e + " door");
                    Assert.AreEqual(inPlay, slot.FrameShown, "a door that is not in play has no frame at the start");
                }
            }
        }

        [UnityTest]
        public IEnumerator StillFloorsKeepOnePieceWalls([Values(1, 2)] int floor)
        {
            yield return LoadFloor(floor, 9UL);
            int pieces = 0;
            foreach ((Room room, int e, RoomEdge slot) in Edges())
            {
                Assert.IsNull(slot.Panels, room.Coord + " edge " + e);
                if (slot.Plug != null)
                {
                    Assert.AreEqual("Wall", slot.Plug.name);
                    Assert.IsNotNull(slot.Plug.GetComponent<BoxCollider>(), "one block");
                    pieces++;
                }
            }

            Assert.Greater(pieces, 10);
        }

        [UnityTest]
        public IEnumerator AWallSlidesOpenAsTheRoomsClose([Values(3, 6)] int floor)
        {
            bool seen = false;
            for (ulong seed = 1; seed <= 12 && !seen; seed++)
            {
                yield return LoadFloor(floor, seed);
                yield return ToTheStartOfTheClose();
                List<RoomEdgePanels> opening = Edges().Select(e => e.Slot.Panels).Where(p => !p.TargetShut).ToList();
                List<RoomEdgePanels> moving = opening.Where(p => p.IsMoving).ToList();
                if (moving.Count == 0)
                {
                    continue;
                }

                seen = true;
                float start = Time.time;
                bool between = false;
                while (Time.time - start < 2f)
                {
                    yield return new WaitForFixedUpdate();
                    between |= moving.Any(p => p.Progress > 0.05f && p.Progress < 0.95f);
                }

                Assert.IsTrue(between, "the panels were seen part way");
                Assert.IsTrue(moving.All(p => Mathf.Approximately(p.Progress, 1f)), "and are all open within 2 s");
                Debug.Log($"SLIDE floor {floor} seed {seed}: {moving.Count} walls slid open");
            }

            Assert.IsTrue(seen, "some wall opened in a move within 12 seeds");
        }

        [UnityTest]
        public IEnumerator AClosingWallStopsAtABodyAndFinishesWhenItLeaves([Values(false, true)] bool anOni)
        {
            yield return LoadFloor(3, 5UL);
            (Room Room, int Edge, RoomEdge Slot) wall = Edges().First(e => e.Slot.PlugOn && e.Slot.Door == null);
            RoomEdgePanels panels = wall.Slot.Panels;
            panels.Snap(true);
            NavBlocks.EdgeAxis(wall.Room, wall.Edge, out Vector3 mid, out Vector3 axis);
            Vector3 stand = new Vector3(mid.x, 0.1f, mid.z);
            int hp = player.Health.CurrentHealth;
            Vector3 where;
            if (anOni)
            {
                oni.MoveTo(stand + Vector3.up * (oni.CurrentHeight * 0.5f));
                oni.Rigid.linearVelocity = Vector3.zero;
                oni.ScriptedPress = Vector3.zero;
                Physics.SyncTransforms();
                yield return Seconds(0.3f);
                where = oni.PhysicalPosition;
            }
            else
            {
                Teleport(player.Controller, stand);
                Physics.SyncTransforms();
                yield return Seconds(0.3f);
                where = player.Controller.PhysicalPosition;
            }

            panels.Close();
            yield return Seconds(3f);
            Assert.IsTrue(panels.TargetShut);
            Assert.IsFalse(panels.IsFullyShut, "it waits for the body in the opening");
            Assert.Greater(panels.Progress, 0f);
            Assert.AreEqual(hp, player.Health.CurrentHealth);
            Vector3 now = anOni ? oni.PhysicalPosition : player.Controller.PhysicalPosition;
            Assert.Less(Vector3.Distance(now, where), 0.05f, "nobody is moved");

            Vector3 away = stand - axis * 3f;
            if (anOni)
            {
                oni.MoveTo(new Vector3(away.x, 0.1f, away.z) + Vector3.up * (oni.CurrentHeight * 0.5f));
            }
            else
            {
                Teleport(player.Controller, new Vector3(away.x, 0.1f, away.z));
            }

            Physics.SyncTransforms();
            yield return Until(() => panels.IsFullyShut, 4f);
            Assert.IsTrue(panels.IsFullyShut, "and closes when the body has gone");
            if (anOni)
            {
                oni.ScriptedPress = null;
            }
        }

        [UnityTest]
        public IEnumerator ALosingDoorsLeavesSlideAwayAndItsFrameStaysUntilTheRoomsDock()
        {
            bool seen = false;
            for (ulong seed = 1; seed <= 16 && !seen; seed++)
            {
                yield return LoadFloor(3, seed);
                Dictionary<Door, bool> before = Edges().Where(e => e.Slot.Door != null && e.Slot.Door.Kind == DoorKind.StandardSwing).ToDictionary(e => e.Slot.Door, e => e.Slot.Door.IsWithdrawn);
                yield return ToTheStartOfTheClose();
                var losing = Edges().Where(e => e.Slot.Door != null && e.Slot.Door.Kind == DoorKind.StandardSwing && e.Slot.Door.IsWithdrawn && !before[e.Slot.Door]).ToList();
                if (losing.Count == 0)
                {
                    continue;
                }

                seen = true;
                foreach (var d in losing)
                {
                    Assert.IsTrue(d.Slot.FrameShown, d.Slot.Door.name + ": the frame stays while the rooms are still closing");
                }

                yield return Seconds(Door.SlideSeconds + 0.3f);
                foreach (var d in losing)
                {
                    Assert.IsTrue(d.Slot.FrameShown, d.Slot.Door.name + ": and still, the rooms have not docked");
                    Assert.IsFalse(map.Doors.Contains(d.Slot.Door));
                }

                Time.timeScale = 4f;
                yield return WaitForPhase(ReconfigPhase.Idle, 30f);
                Time.timeScale = 1f;
                yield return new WaitForFixedUpdate();
                foreach (var d in losing)
                {
                    Assert.IsFalse(d.Slot.FrameShown, d.Slot.Door.name + ": gone once the rooms dock");
                }
            }

            Assert.IsTrue(seen, "some door lost its place in a move within 16 seeds");
        }

        [UnityTest]
        public IEnumerator ANewWinnerDoorSlidesBackAndWorks()
        {
            bool seen = false;
            for (ulong seed = 1; seed <= 16 && !seen; seed++)
            {
                yield return LoadFloor(3, seed);
                Dictionary<Door, bool> before = Edges().Where(e => e.Slot.Door != null && e.Slot.Door.Kind == DoorKind.StandardSwing).ToDictionary(e => e.Slot.Door, e => e.Slot.Door.IsWithdrawn);
                yield return ToTheStartOfTheClose();
                var winners = Edges().Where(e => e.Slot.Door != null && e.Slot.Door.Kind == DoorKind.StandardSwing && !e.Slot.Door.IsWithdrawn && before[e.Slot.Door]
                    && !e.Slot.Door.FacesNothing).ToList();
                if (winners.Count == 0)
                {
                    continue;
                }

                seen = true;
                Time.timeScale = 4f;
                yield return WaitForPhase(ReconfigPhase.Idle, 30f);
                Time.timeScale = 1f;
                yield return Seconds(Door.SlideSeconds + 0.6f);
                var winner = winners[0];
                Door door = winner.Slot.Door;
                Assert.IsTrue(map.Doors.Contains(door));
                Assert.IsFalse(door.IsWithdrawn);
                Assert.IsTrue(door.LeafCollider(0).enabled && door.LeafCollider(1).enabled, "solid again on its hinges");
                Vector3 start = door.Midpoint - door.Normal * 2.2f;
                Teleport(player.Controller, new Vector3(start.x, 0.1f, start.z));
                player.transform.rotation = Quaternion.LookRotation(door.Normal);
                Physics.SyncTransforms();
                yield return null;
                scripted.Current = new PlayerInputFrame { MoveY = 1f };
                yield return Seconds(4f);
                scripted.Current = default;
                Assert.Greater(Vector3.Dot(player.Controller.PhysicalPosition - door.Midpoint, door.Normal), 0.8f, "the player pushed the door open and walked through");
            }

            Assert.IsTrue(seen, "some door came back into play in a move within 16 seeds");
        }

        [UnityTest]
        public IEnumerator ABreakerWalksThroughAfterAWallSlidOpen()
        {
            yield return LoadFloor(3, 5UL, breaker: true);
            (Room Room, int Edge, RoomEdge Slot) wall = Edges().First(e => e.Slot.PlugOn && e.Slot.Door == null && e.Room != null
                && Layout.Edges(RoomMap.ToId(e.Room))[e.Edge].Across.HasValue);
            RoomId id = RoomMap.ToId(wall.Room);
            ResolvedEdge across = Layout.Edges(id)[wall.Edge];
            map.RoomDoors[id, wall.Edge] = EdgeDoorKind.Swing;
            Layout.Refresh();
            RoomEdgeApplier.Apply(map, new[] { (id, wall.Edge) });
            RoomEdgeApplier.CloseWalls(map);
            yield return Seconds(RoomEdgePanels.Seconds + Door.SlideSeconds + 0.5f);
            Door door = wall.Slot.Door;
            Assert.IsNotNull(door);
            Assert.IsFalse(wall.Slot.PlugOn);
            Assert.IsFalse(map.Get(across.Across.Value).Edges[across.AcrossLocalEdge].PlugOn);

            Vector3 along = door.Normal;
            Vector3 start = door.Midpoint - along * 4f;
            oni.ScriptedPress = Vector3.zero;
            oni.transform.rotation = Quaternion.LookRotation(along);
            oni.MoveTo(new Vector3(start.x, 0.1f + oni.CurrentHeight * 0.5f, start.z));
            oni.Rigid.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            oni.ScriptedPress = along * oni.PatrolSpeed;
            yield return Until(() => Vector3.Dot(oni.PhysicalPosition - door.Midpoint, along) > 2.5f, 15f);
            oni.ScriptedPress = null;
            Assert.Greater(Vector3.Dot(oni.PhysicalPosition - door.Midpoint, along), 2.5f, "the Breaker went through the opening the panels made");
        }

        [UnityTest]
        public IEnumerator ResettingMidSlideLeavesEveryWallAsTheFloorBegan()
        {
            yield return LoadFloor(3, 5UL);
            var first = Edges().ToDictionary(e => e.Slot, e => (e.Slot.Panels.Progress, e.Slot.Door != null && e.Slot.Door.IsWithdrawn, e.Slot.FrameShown));
            game.Reconfig.TriggerNow();
            Time.timeScale = 4f;
            yield return WaitForPhase(ReconfigPhase.Closing, 60f);
            Time.timeScale = 1f;
            yield return Seconds(0.4f);
            Assert.IsTrue(Edges().Any(e => e.Slot.Panels.IsMoving || (e.Slot.Door != null && e.Slot.Door.Kind == DoorKind.StandardSwing)), "setup: the close is under way");
            game.ResetRound();
            yield return null;
            yield return null;
            foreach ((Room room, int e, RoomEdge slot) in Edges())
            {
                if (!first.ContainsKey(slot))
                {
                    continue;
                }

                Assert.IsFalse(slot.Panels.IsMoving, room.Coord + " edge " + e);
                Assert.AreEqual(first[slot].Item1, slot.Panels.Progress, 1e-4f, room.Coord + " edge " + e + " panels");
                Assert.AreEqual(first[slot].Item2, slot.Door != null && slot.Door.IsWithdrawn, room.Coord + " edge " + e + " door");
                Assert.AreEqual(first[slot].Item3, slot.FrameShown, room.Coord + " edge " + e + " frame");
            }
        }
    }
}
