using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>The floor warns, spreads apart, holds and closes again; everything on it is carried.</summary>
    public class ReconfigDirectorPlayTests : GrabArenaTests
    {
        private const float HexWidth = 7.5f * 1.7320508f;

        [TearDown]
        public void DirectorTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
            Time.timeScale = 1f;
        }

        private static IEnumerator LoadFloor(int floor, bool keepOnis = false)
        {
            GrayboxBootstrap.StartFloor = floor;
            yield return Load(1);
            if (!keepOnis)
            {
                foreach (OniController each in Object.FindObjectsOfType<OniController>())
                {
                    each.gameObject.SetActive(false);
                }
            }
        }

        private static IEnumerator Until(System.Func<bool> done, float gameSeconds, string what)
        {
            float start = Time.time;
            while (!done())
            {
                Assert.Less(Time.time - start, gameSeconds, "timed out waiting for " + what);
                yield return null;
            }
        }

        private static IEnumerable<(Room, Room)> Neighbours()
        {
            List<Room> rooms = Object.FindObjectsOfType<Room>().ToList();
            for (int i = 0; i < rooms.Count; i++)
            {
                for (int j = i + 1; j < rooms.Count; j++)
                {
                    if (Mathf.Abs(Vector3.Distance(rooms[i].Platform.Home, rooms[j].Platform.Home) - HexWidth) < 0.1f)
                    {
                        yield return (rooms[i], rooms[j]);
                    }
                }
            }
        }

        private static void AssertAllHome()
        {
            foreach (Room room in Object.FindObjectsOfType<Room>())
            {
                Assert.Less(Vector3.Distance(room.Center, room.Platform.Home), 1e-3f, "Center of " + room.Coord);
                Assert.Less(Vector3.Distance(room.transform.position, room.Platform.Home), 1e-3f, "transform of " + room.Coord);
            }
        }

        private static void AssertGapsAre(float gap)
        {
            int pairs = 0;
            foreach (var pair in Neighbours())
            {
                float between = Vector3.Distance(pair.Item1.Center, pair.Item2.Center) - HexWidth;
                Assert.AreEqual(gap, between, 0.05f, $"gap between {pair.Item1.Coord} and {pair.Item2.Coord}");
                pairs++;
            }

            Assert.Greater(pairs, 3);
        }

        [UnityTest]
        public IEnumerator FloorThreeSpreadsAtAMinuteAndComesBackExactly()
        {
            yield return LoadFloor(3);
            GrayboxGame game = GrayboxGame.Instance;
            Assert.IsNotNull(game.Reconfig);
            Assert.AreEqual(ReconfigPhase.Idle, game.Reconfig.Phase);
            AssertAllHome();
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Swapping, 30f, "the rooms to be apart");
            yield return null;
            AssertGapsAre(ReconfigRules.SpreadGap);
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Idle, 30f, "the rooms to close");
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(1, game.Reconfig.Done);
            AssertAllHome();
        }

        [UnityTest]
        public IEnumerator ANewRunStartsOnTheStartFloorToo()
        {
            yield return LoadFloor(3);
            GrayboxGame game = GrayboxGame.Instance;
            game.Run.Begin();
            typeof(GrayboxGame).GetMethod("StartNewRun", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(game, null);
            Assert.AreEqual(3, game.Run.CurrentFloor);
            Assert.AreEqual(3, game.Run.CurrentFloorState.FloorNumber);
        }

        [UnityTest]
        public IEnumerator FloorOneHasNoDirector()
        {
            yield return LoadFloor(1);
            Assert.IsNull(GrayboxGame.Instance.Reconfig);
        }

        public static ulong[] Seeds => new ulong[] { 11UL, 12UL, 13UL, 14UL, 15UL };

        /// <summary>
        /// A whole real floor (props, towers, onis, all asleep by then as after a minute of play): after one move every prop is still
        /// there, near where it stood; the player and every oni are on the floor; the onis walk on.
        /// </summary>
        [UnityTest]
        public IEnumerator ARealFloorComesThroughAMove([ValueSource(nameof(Seeds))] ulong seed)
        {
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.SeedOverride = seed;
            yield return LoadFloor(3, keepOnis: true);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig rig = game.Players[0];
            List<OniController> onis = game.Onis.Where(o => o != null && o.gameObject.activeSelf).ToList();
            foreach (OniController oni in onis)
            {
                oni.HoldOff(600f);
            }

            Time.timeScale = 4f;
            List<PhysicalProp> props = Object.FindObjectsOfType<PhysicalProp>().ToList();
            Assert.Greater(props.Count, 0, "the floor has movable props");
            float settle = Time.time;
            while (Time.time - settle < 12f && props.Any(p => !p.Body.IsSleeping()))
            {
                rig.Health.SetCurrent(100);
                yield return null;
            }

            int asleep = props.Count(p => p.Body.IsSleeping());
            Dictionary<PhysicalProp, Vector3> before = props.ToDictionary(p => p, p => p.Body.position);
            // Asleep, as after a minute of play in a quiet room: the room's first step has to wake them.
            foreach (PhysicalProp prop in props)
            {
                prop.Body.Sleep();
            }

            // Each prop and pickup belongs to the room it stands in: it keeps its place in that room's own frame wherever the room goes
            // (a room may be moved to another cell and turned, so the offset from home no longer says where it should be).
            Room RoomAt(Vector3 world) => Object.FindObjectsOfType<Room>().OrderBy(r => Vector3.Distance(r.Platform.Home, world)).First();
            Dictionary<PhysicalProp, (Room Room, Vector3 Local)> propPlace = props.ToDictionary(p => p, p => { Room r = RoomAt(before[p]); return (r, r.Platform.ToLocal(before[p])); });
            Dictionary<PickupItem, Vector3> pickups = Object.FindObjectsOfType<PickupItem>().ToDictionary(p => p, p => p.transform.position);
            Dictionary<PickupItem, (Room Room, Vector3 Local)> pickupPlace = pickups.ToDictionary(p => p.Key, p => { Room r = RoomAt(p.Value); return (r, r.Platform.ToLocal(p.Value)); });
            Assert.Greater(pickups.Count, 0, "the floor has pickups");
            game.Reconfig.TriggerNow();
            float worstApart = 0f;
            float worstPickup = 0f;
            int total = game.Reconfig.Done;
            float started = Time.time;
            while (game.Reconfig.Done == total)
            {
                Assert.Less(Time.time - started, 40f, "the move ends");
                rig.Health.SetCurrent(100);
                if (game.Reconfig.Phase == ReconfigPhase.Swapping)
                {
                    foreach (KeyValuePair<PickupItem, Vector3> each in pickups)
                    {
                        if (each.Key != null)
                        {
                            (Room room, Vector3 local) = pickupPlace[each.Key];
                            worstPickup = Mathf.Max(worstPickup, Vector3.Distance(each.Key.transform.position, room.Platform.ToWorld(local)));
                        }
                    }

                    foreach (PhysicalProp prop in props)
                    {
                        // A cylinder lying down rolls: the floor goes from under it, and it is meant to.
                        if (prop != null && prop.Spec.RollingResistance <= 0f)
                        {
                            (Room room, Vector3 local) = propPlace[prop];
                            float off = Vector3.Distance(prop.Body.position, room.Platform.ToWorld(local));
                            worstApart = Mathf.Max(worstApart, off);
                        }
                    }
                }

                yield return null;
            }

            yield return Seconds(0.5f);
            float worstHome = 0f;
            float worstRolled = 0f;
            foreach (PhysicalProp prop in props)
            {
                Assert.IsTrue(prop != null, "a prop fell out of its room");
                (Room room, Vector3 local) = propPlace[prop];
                float fromItsPlace = Vector3.Distance(prop.Body.position, room.Platform.ToWorld(local));
                if (prop.Spec.RollingResistance > 0f)
                {
                    // A cylinder lying down rolls when the floor goes from under it (and turns); it stays on a floor, that is all.
                    Assert.Greater(prop.Body.position.y, -0.5f, "a rolling prop is still on a floor");
                    worstRolled = Mathf.Max(worstRolled, fromItsPlace);
                }
                else
                {
                    worstHome = Mathf.Max(worstHome, fromItsPlace);
                }
            }

            Debug.Log($"REALFLOOR seed {seed}: {props.Count} props, {asleep} asleep before; worst off its place apart {worstApart:F2} m, home {worstHome:F2} m (rolling props {worstRolled:F2} m), pickups {worstPickup:F2} m; onis {onis.Count(o => o.gameObject.activeSelf)}/{onis.Count}; player y {rig.Controller.PhysicalPosition.y:F2}");
            Assert.Less(worstPickup, 0.3f, "the pickups rode their rooms (they bob by 0.08 m)");
            Assert.Less(worstApart, 1.5f, "the props rode their rooms");
            Assert.Less(worstHome, 3f, "the props came to rest with their rooms");
            Assert.IsTrue(rig.IsActive, "the player stood through it");
            Assert.Greater(rig.Controller.PhysicalPosition.y, -0.5f, "the player is on the floor");
            // One standing in a doorway when the rooms part can go over the edge (physics, as for the player); it comes back.
            float back = Time.time;
            while (Time.time - back < AbyssRules.OniRespawnSeconds + 1f && !onis.All(o => o.gameObject.activeSelf))
            {
                rig.Health.SetCurrent(100);
                yield return null;
            }

            Assert.IsTrue(onis.All(o => o.gameObject.activeSelf), "an oni that fell is back");
            Dictionary<OniController, Vector3> at = onis.ToDictionary(o => o, o => o.PhysicalPosition);
            float walk = Time.time;
            Dictionary<OniController, float> walked = onis.ToDictionary(o => o, o => 0f);
            while (Time.time - walk < 24f)
            {
                rig.Health.SetCurrent(100);
                foreach (OniController oni in onis)
                {
                    walked[oni] = Mathf.Max(walked[oni], Vector3.Distance(oni.PhysicalPosition, at[oni]));
                }

                yield return null;
            }

            foreach (OniController oni in onis)
            {
                // Over 24 s; one that has caught up with the player presses against them (it is held off from touching) and stays.
                if (Vector3.Distance(oni.PhysicalPosition, rig.Controller.PhysicalPosition) > 2.5f)
                {
                    Assert.Greater(walked[oni], 0.5f, "the oni walks on after the move");
                }
            }
        }

        [UnityTest]
        public IEnumerator AnItemKnockedLooseRidesTheRoomItLandsIn()
        {
            yield return LoadFloor(3);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig rig = game.Players[0];
            rig.Inventory.Slots[0] = PickupType.LockpickKit;
            typeof(PlayerGrab).GetMethod("DropHeldItem", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(rig.Grab, new object[] { rig });
            PickupItem dropped = Object.FindObjectsOfType<PickupItem>().First(p => p.Type == PickupType.LockpickKit && Vector3.Distance(p.transform.position, rig.transform.position) < 3.5f);
            dropped.LockedUntil = float.MaxValue;
            Room room = game.Map.Nearest(dropped.transform.position);
            Vector3 fromRoom = dropped.transform.position - room.Center;
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Swapping, 30f, "the rooms to be apart");
            yield return null;
            Assert.Less(Vector3.Distance(dropped.transform.position - room.Center, fromRoom), 0.2f, "it stays on its room's floor (it bobs by 0.08 m)");
        }

        [UnityTest]
        public IEnumerator EveryLayoutSpreadsEvenly([ValueSource(nameof(Seeds))] ulong seed)
        {
            GrayboxBootstrap.SeedOverride = seed;
            yield return LoadFloor(3);
            GrayboxGame game = GrayboxGame.Instance;
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Swapping, 30f, "the rooms to be apart");
            yield return null;
            Debug.Log("LAYOUT seed " + seed + ": " + Object.FindObjectsOfType<Room>().Length + " rooms");
            AssertGapsAre(ReconfigRules.SpreadGap);
            // Every room can be walked in: its floor is under its middle.
            foreach (Room room in Object.FindObjectsOfType<Room>())
            {
                Assert.IsTrue(Physics.Raycast(room.Center + Vector3.up * 2f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore), "floor under " + room.Coord);
            }
        }

        [UnityTest]
        public IEnumerator PausingMidMoveResumesWhereItWas()
        {
            yield return LoadFloor(3);
            GrayboxGame game = GrayboxGame.Instance;
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Spreading && game.Reconfig.Spread01 > 0.3f, 30f, "the rooms to be on the move");
            Time.timeScale = 1f;
            game.TogglePause();
            Assert.IsTrue(game.IsPaused);
            yield return new WaitForSecondsRealtime(0.2f);
            Room room = Object.FindObjectsOfType<Room>().OrderByDescending(r => (r.Center - r.Platform.Home).magnitude).First();
            Vector3 frozen = room.Center;
            float spread = game.Reconfig.Spread01;
            yield return new WaitForSecondsRealtime(1f);
            Assert.Less(Vector3.Distance(room.Center, frozen), 1e-4f, "the room did not move while paused");
            Assert.AreEqual(spread, game.Reconfig.Spread01, 1e-5f);
            game.TogglePause();
            Time.timeScale = 4f;
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Swapping, 30f, "the move to finish after the pause");
            AssertGapsAre(ReconfigRules.SpreadGap);
        }

        [UnityTest]
        public IEnumerator ResettingMidSpreadPutsEveryRoomHome()
        {
            yield return LoadFloor(3);
            GrayboxGame game = GrayboxGame.Instance;
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Spreading && game.Reconfig.Spread01 > 0.3f, 30f, "the rooms to be on the move");
            Time.timeScale = 1f;
            RoomPlatform[] platforms = Object.FindObjectsOfType<RoomPlatform>();
            game.ResetRound();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(ReconfigPhase.Idle, game.Reconfig.Phase);
            Assert.IsFalse(game.Reconfig.IsApart);
            AssertAllHome();
            yield return Seconds(0.5f);
            AssertAllHome();
        }

        [UnityTest]
        public IEnumerator TheSpikesWaitWhileApart()
        {
            yield return LoadFloor(3);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig rig = game.Players[0];
            rig.Pressure.SetSafeSeconds(1000f);
            yield return Seconds(1f);
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.IsApart, 30f, "the rooms to start");
            yield return null;
            float clock = rig.Pressure.CurrentRoomTime;
            yield return Seconds(2f);
            Assert.AreEqual(clock, rig.Pressure.CurrentRoomTime, 0.05f, "the stay clock waits while the rooms are apart");
            yield return Until(() => !game.Reconfig.IsApart, 40f, "the rooms to be home");
            Time.timeScale = 1f;
            float home = rig.Pressure.CurrentRoomTime;
            yield return Seconds(1f);
            Assert.Greater(rig.Pressure.CurrentRoomTime, home + 0.5f, "and runs again once they are");
        }

        [UnityTest]
        public IEnumerator AnOniStandsStillOnItsRoomWhileApart()
        {
            yield return LoadFloor(3, keepOnis: true);
            GrayboxGame game = GrayboxGame.Instance;
            OniController oni = game.Onis.First(o => o != null && o.gameObject.activeSelf);
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.IsApart, 30f, "the rooms to start");
            Time.timeScale = 1f;
            Room room = Object.FindObjectsOfType<Room>().OrderBy(r => Vector3.Distance(r.Center, oni.PhysicalPosition)).First();
            oni.HoldOff(600f);
            oni.MoveTo(room.Center + Vector3.right * 2f + Vector3.up * (oni.Body.Height * 0.5f + 0.05f));
            Physics.SyncTransforms();
            yield return Seconds(0.4f);
            Vector3 offset0 = oni.PhysicalPosition - room.Center;
            float worst = 0f;
            while (game.Reconfig.Phase != ReconfigPhase.Swapping && game.Reconfig.IsApart)
            {
                worst = Mathf.Max(worst, Vector3.Distance(oni.PhysicalPosition - room.Center, offset0));
                yield return null;
            }

            Assert.Less(worst, 0.3f, "the oni stayed where it stood on its room");
        }

        [UnityTest]
        public IEnumerator TheTimeBetweenDoesNotCountTheMove()
        {
            yield return LoadFloor(6);
            GrayboxGame game = GrayboxGame.Instance;
            // The player would die of the spikes in the minutes this takes.
            game.Players[0].Pressure.SetSafeSeconds(100000f);
            Time.timeScale = 5f;
            game.Reconfig.TriggerNow();
            float waitStart = Time.time;
            while (game.Reconfig.Done != 1)
            {
                Assert.Less(Time.time - waitStart, 60f, "timed out waiting for the first move to close");
                yield return new WaitForFixedUpdate();
            }

            float closedAt = Time.fixedTime;
            waitStart = Time.time;
            while (game.Reconfig.Phase != ReconfigPhase.Warning)
            {
                Assert.Less(Time.time - waitStart, 200f, "timed out waiting for the second warning");
                yield return new WaitForFixedUpdate();
            }

            Assert.AreEqual(ReconfigRules.NextDelay - ReconfigRules.WarningSeconds, Time.fixedTime - closedAt, 0.6f);
        }
    }
}
