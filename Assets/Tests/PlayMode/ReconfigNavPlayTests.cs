using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>After a move the onis and the navigation read the new floor: new doors are used, walled-up doors are not, props are where the rooms carried them.</summary>
    public class ReconfigNavPlayTests : GrabArenaTests
    {
        private RoomMap map;
        private PlayerRig player;

        [TearDown]
        public void NavTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.ArchetypesEnabled = false;
            Time.timeScale = 1f;
        }

        private IEnumerator LoadFloor(int floor, ulong seed, bool onis = false)
        {
            GrayboxBootstrap.StartFloor = floor;
            GrayboxBootstrap.SeedOverride = seed;
            yield return Load(1);
            game = GrayboxGame.Instance;
            map = game.Map;
            player = game.Players[0];
            player.Pressure.SetSafeSeconds(100000f);
            if (!onis)
            {
                foreach (OniController each in Object.FindObjectsOfType<OniController>())
                {
                    each.gameObject.SetActive(false);
                }
            }
        }

        private ArrangedLayout Layout => (ArrangedLayout)map.Layout;

        private RoomId ExitRoom => RoomMap.ToId(ExitGate.Instance.ExitRoom);

        /// <summary>Changes the doors of an edge (both sides), lets the layout and the walls follow and tells the navigation, as a move would.</summary>
        private void Rewire(RoomId a, int local, EdgeDoorKind kind)
        {
            ResolvedEdge edge = Layout.Edges(a)[local];
            map.RoomDoors[a, local] = kind;
            if (edge.Across.HasValue)
            {
                map.RoomDoors[edge.Across.Value, edge.AcrossLocalEdge] = EdgeDoorKind.None;
            }

            Layout.Refresh();
            RoomEdgeApplier.Apply(map, kind == EdgeDoorKind.Swing ? new[] { (a, local) } : new (RoomId, int)[0]);
            RoomEdgeApplier.CloseWalls(map);
            map.RebuildAfterMove();
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.ForgetRoute();
            }
        }

        private List<int> OpenEdges(RoomId id) => Enumerable.Range(0, 6).Where(e => Layout.Edges(id)[e].State == EdgeState.Open).ToList();

        [UnityTest]
        public IEnumerator AfterAMoveAnOniWalksThroughANewlyOpenedDoor()
        {
            yield return LoadFloor(3, 52UL, onis: true);
            RoomId exit = ExitRoom;
            RoomId spawn = RoomMap.ToId(map.Nearest(game.SpawnPosition));
            // A dead end with a wall onto another room: the new door is its only way to anywhere else.
            Room a = null;
            int wallEdge = -1;
            foreach (Room room in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                RoomId id = RoomMap.ToId(room);
                if (id == exit || id == spawn || OpenEdges(id).Count != 1)
                {
                    continue;
                }

                for (int e = 0; e < 6 && wallEdge < 0; e++)
                {
                    ResolvedEdge edge = Layout.Edges(id)[e];
                    if (edge.State == EdgeState.Wall && edge.Across.HasValue && edge.Across.Value != spawn)
                    {
                        a = room;
                        wallEdge = e;
                    }
                }

                if (wallEdge >= 0)
                {
                    break;
                }
            }

            Assert.IsNotNull(a, "the floor should have a dead end beside a wall");
            RoomId aId = RoomMap.ToId(a);
            Room b = map.Get(Layout.Edges(aId)[wallEdge].Across.Value);
            Rewire(aId, OpenEdges(aId)[0], EdgeDoorKind.None);
            Rewire(aId, wallEdge, EdgeDoorKind.Swing);
            Assert.AreEqual(1, OpenEdges(aId).Count, "the new door is the only way out of the room");

            OniController oni = Object.FindObjectsOfType<OniController>().First(o => o.gameObject.activeSelf);
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (each != oni)
                {
                    each.gameObject.SetActive(false);
                }
            }

            oni.HoldOff(0f);
            oni.MoveTo(a.Center + Vector3.up * (oni.Body.Height * 0.5f + 0.05f));
            Physics.SyncTransforms();
            Teleport(player.Controller, new Vector3(map.Get(spawn).Center.x, 0.1f, map.Get(spawn).Center.z));
            Time.timeScale = 3f;
            bool through = false;
            float start = Time.time;
            while (Time.time - start < 90f && !through)
            {
                through = map.Nearest(oni.PhysicalPosition) == b;
                yield return null;
            }

            Time.timeScale = 1f;
            Assert.IsTrue(through, "the oni left its dead end through the door the move opened (30 s of game time at normal speed)");
        }

        [UnityTest]
        public IEnumerator AnOniDoesNotWalkIntoAWallThatUsedToBeADoor()
        {
            yield return LoadFloor(3, 52UL, onis: true);
            RoomId exit = ExitRoom;
            Room a = null;
            int doorEdge = -1;
            foreach (Room room in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                RoomId id = RoomMap.ToId(room);
                List<int> open = OpenEdges(id);
                if (id != exit && open.Count >= 2)
                {
                    a = room;
                    doorEdge = open[0];
                    break;
                }
            }

            Assert.IsNotNull(a);
            RoomId aId = RoomMap.ToId(a);
            OniController oni = Object.FindObjectsOfType<OniController>().First(o => o.gameObject.activeSelf);
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (each != oni)
                {
                    each.gameObject.SetActive(false);
                }
            }

            Rewire(aId, doorEdge, EdgeDoorKind.None);
            oni.HoldOff(0f);
            oni.MoveTo(a.Center + Vector3.up * (oni.Body.Height * 0.5f + 0.05f));
            Physics.SyncTransforms();
            Teleport(player.Controller, new Vector3(map.Get(exit).Center.x, 0.1f, map.Get(exit).Center.z));

            float still = 0f;
            float worst = 0f;
            float start = Time.time;
            while (Time.time - start < 30f)
            {
                bool deliberate = oni.LastIntent.Hold || oni.LastIntent.Scan || oni.IsStunned || oni.IsGrabbing;
                if (oni.PlanarVelocity.magnitude < 0.15f && !deliberate)
                {
                    still += Time.deltaTime;
                    worst = Mathf.Max(worst, still);
                }
                else
                {
                    still = 0f;
                }

                yield return null;
            }

            Assert.Less(worst, 2f, "the oni never pressed on a wall for more than two seconds");
        }

        [UnityTest]
        public IEnumerator ATurnedRoomsPropsAreWhereTheGridThinks()
        {
            GrayboxBootstrap.PropsEnabled = true;
            yield return LoadFloor(3, 52UL);
            BodySpec body = BodySpec.Stalker();
            Room room = null;
            Collider prop = null;
            foreach (Room each in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                if (each == map.Nearest(game.SpawnPosition))
                {
                    continue;
                }

                Collider[] fixedProps = each.GetComponentsInChildren<Collider>().Where(c => c.name.StartsWith("Prop_") && c.GetComponentInParent<AnchoredProp>() != null).ToArray();
                // One piece of furniture only (the old place is then free), and no low passage: those rooms do not turn.
                if (fixedProps.Length == 1 && Vector3.Distance(fixedProps[0].bounds.center, each.Center) > 3f)
                {
                    room = each;
                    prop = fixedProps[0];
                    break;
                }
            }

            Assert.IsNotNull(prop, "a room with one piece of fixed furniture");
            RoomId id = RoomMap.ToId(room);
            Vector3 oldCentre = prop.bounds.center;
            // Turned two steps in place (a room turns about its middle; the furniture goes with it).
            map.Arrangement.Place(id, room.Cell, room.Turn + 2);
            ReconfigDirector.Settle(room, room.Cell, room.Turn + 2);
            Layout.Refresh();
            map.RebuildAfterMove();
            Physics.SyncTransforms();
            Vector3 newCentre = prop.bounds.center;
            Assert.Greater(Vector3.Distance(oldCentre, newCentre), 1f, "the furniture moved with the room");
            RoomNavGrid grid = NavBlocks.Grid(map, room, body, 1f);
            Assert.IsNotNull(grid);
            Assert.IsTrue(grid.IsBlocked(newCentre.x, newCentre.z, false), "the grid has the furniture where the room carried it");
            Assert.IsFalse(grid.IsBlocked(oldCentre.x, oldCentre.z, false), "and not where it used to stand");
        }

        /// <summary>Seeds 1 to 8; floor 3 seed 7 is the one the earlier run left with an oni shut in Room_1_2 (D-081).</summary>
        public static ulong[] OniSeeds => new ulong[] { 1UL, 2UL, 3UL, 4UL, 5UL, 6UL, 7UL, 8UL };

        [UnityTest]
        public IEnumerator OnisNeverStandInARoomTheyCannotLeave([Values(3, 6)] int floor, [ValueSource(nameof(OniSeeds))] ulong seed)
        {
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.ArchetypesEnabled = true;
            yield return LoadFloor(floor, seed, onis: true);
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            foreach (OniController oni in onis)
            {
                oni.HoldOff(600f);
            }

            int done = game.Reconfig.Done;
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            float start = Time.time;
            while (game.Reconfig.Done == done && Time.time - start < 60f)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            Assert.AreEqual(done + 1, game.Reconfig.Done);
            yield return new WaitForFixedUpdate();
            float back = Time.time;
            while (Time.time - back < AbyssRules.OniRespawnSeconds + 1f && !onis.All(o => o.gameObject.activeSelf))
            {
                yield return null;
            }

            Assert.IsTrue(onis.All(o => o.gameObject.activeSelf), "an oni that fell is back");
            Dictionary<OniController, Vector3> at = onis.ToDictionary(o => o, o => o.PhysicalPosition);
            Dictionary<OniController, float> walked = onis.ToDictionary(o => o, o => 0f);
            foreach (OniController oni in onis)
            {
                oni.HoldOff(0f);
            }

            Time.timeScale = 3f;
            float walk = Time.time;
            while (Time.time - walk < 45f)
            {
                player.Health.SetCurrent(100);
                foreach (OniController oni in onis)
                {
                    walked[oni] = Mathf.Max(walked[oni], Vector3.Distance(oni.PhysicalPosition, at[oni]));
                }

                yield return null;
            }

            Time.timeScale = 1f;
            foreach (OniController oni in onis)
            {
                Assert.Greater(oni.PhysicalPosition.y, -1f, oni.name + " fell");
                if (Vector3.Distance(oni.PhysicalPosition, player.Controller.PhysicalPosition) > 2.5f)
                {
                    Assert.Greater(walked[oni], 5f, oni.name + " walked on after the move");
                }
            }
        }

        [UnityTest]
        public IEnumerator ARoundResetAfterAMovePutsTheFixedBlocksBackWithTheirRooms()
        {
            GrayboxBootstrap.PropsEnabled = true;
            yield return LoadFloor(6, 3UL);
            Dictionary<RoomId, (float X, float Z)[]> built = FixedBlocks();
            int done = game.Reconfig.Done;
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            float start = Time.time;
            while (game.Reconfig.Done == done && Time.time - start < 60f)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            Assert.AreEqual(done + 1, game.Reconfig.Done);
            Assert.IsTrue(built.Any(pair => !Same(pair.Value, FixedBlocks()[pair.Key])), "the move took some blocks elsewhere");

            game.ResetRound();
            yield return new WaitForFixedUpdate();
            foreach (KeyValuePair<RoomId, (float X, float Z)[]> pair in built)
            {
                Assert.IsTrue(Same(pair.Value, FixedBlocks()[pair.Key]), "the blocks of room " + pair.Key + " are back where they were built");
            }
        }

        private Dictionary<RoomId, (float X, float Z)[]> FixedBlocks()
        {
            return map.Rooms.ToDictionary(RoomMap.ToId, room => map.PropsIn(RoomMap.ToId(room))
                .Where(box => box.Mass <= 0f || float.IsInfinity(box.Mass))
                .Select(box => (box.CenterX, box.CenterZ)).OrderBy(c => c.CenterX).ThenBy(c => c.CenterZ).ToArray());
        }

        private static bool Same((float X, float Z)[] a, (float X, float Z)[] b)
        {
            return a.Length == b.Length && a.Zip(b, (p, q) => Mathf.Abs(p.X - q.X) < 0.01f && Mathf.Abs(p.Z - q.Z) < 0.01f).All(ok => ok);
        }

        [UnityTest]
        public IEnumerator SomeoneIsCaughtAcrossANewDoor()
        {
            yield return LoadFloor(3, 52UL, onis: true);
            RoomId exit = ExitRoom;
            Room a = null;
            int wallEdge = -1;
            foreach (Room room in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                RoomId id = RoomMap.ToId(room);
                for (int e = 0; e < 6 && wallEdge < 0; e++)
                {
                    ResolvedEdge edge = Layout.Edges(id)[e];
                    if (id != exit && edge.State == EdgeState.Wall && edge.Across.HasValue && edge.Across.Value != exit)
                    {
                        a = room;
                        wallEdge = e;
                    }
                }

                if (wallEdge >= 0)
                {
                    break;
                }
            }

            Assert.IsNotNull(a);
            RoomId aId = RoomMap.ToId(a);
            Room b = map.Get(Layout.Edges(aId)[wallEdge].Across.Value);
            Rewire(aId, wallEdge, EdgeDoorKind.Swing);
            Door door = a.Edges[wallEdge].Door;
            OniController oni = Object.FindObjectsOfType<OniController>().First(o => o.gameObject.activeSelf);
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (each != oni)
                {
                    each.gameObject.SetActive(false);
                }
            }

            door.PlaceLeaves(88f);
            Vector3 normal = door.Normal;
            oni.HoldOff(0f);
            oni.MoveTo(door.Midpoint - normal * 3f + Vector3.up * (oni.Body.Height * 0.5f + 0.05f));
            Teleport(player.Controller, new Vector3(door.Midpoint.x + normal.x * 3f, 0.1f, door.Midpoint.z + normal.z * 3f));
            player.Controller.transform.rotation = Quaternion.LookRotation(-normal);
            Physics.SyncTransforms();
            int hp = player.Health.CurrentHealth;
            float start = Time.time;
            while (Time.time - start < 20f && !player.Grab.IsBusy && player.Health.CurrentHealth >= hp)
            {
                yield return null;
            }

            Assert.IsTrue(player.Grab.IsBusy || player.Health.CurrentHealth < hp, "the oni caught the player across the door the move opened");
            Assert.IsNotNull(b);
        }

        [UnityTest]
        public IEnumerator AfterAMoveEachOniStartsWithOnlyItsOwnRoomExploredAndExploresOutward()
        {
            yield return LoadFloor(3, 52UL, onis: true);
            OniController[] onis = Object.FindObjectsOfType<OniController>().Where(o => o.gameObject.activeSelf).ToArray();
            Assert.Greater(onis.Length, 0);
            foreach (OniController oni in onis)
            {
                Assert.IsNotNull(oni.CognitiveMap);
                Assert.IsFalse(oni.CognitiveMap.IsUncertain, "before any move the floor map is known");
                oni.HoldOff(600f);
            }

            int done = game.Reconfig.Done;
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            float start = Time.time;
            while (game.Reconfig.Done == done && Time.time - start < 60f)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            Assert.AreEqual(done + 1, game.Reconfig.Done);
            yield return new WaitForFixedUpdate();

            foreach (OniController oni in onis)
            {
                if (oni.gameObject.activeSelf)
                {
                    Assert.IsTrue(oni.CognitiveMap.IsUncertain, oni.name + " cognitive map turns uncertain after move");
                    Assert.AreEqual(1, oni.CognitiveMap.ExploredCount, oni.name + " starts knowing only its own room");
                }

                oni.HoldOff(0f);
            }

            Time.timeScale = 3f;
            float walkStart = Time.time;
            while (Time.time - walkStart < 45f && !onis.All(o => o.gameObject.activeSelf && o.CognitiveMap.ExploredCount > 1))
            {
                player.Health.SetCurrent(100);
                yield return null;
            }

            Time.timeScale = 1f;
            foreach (OniController oni in onis)
            {
                Assert.IsTrue(oni.gameObject.activeSelf, oni.name + " active");
                Assert.Greater(oni.CognitiveMap.ExploredCount, 1, oni.name + " explored beyond its starting room");
            }

            game.ResetRound();
            yield return new WaitForFixedUpdate();
            foreach (OniController oni in onis)
            {
                Assert.IsFalse(oni.CognitiveMap.IsUncertain, oni.name + " restored full map on round reset");
            }
        }
    }
}
