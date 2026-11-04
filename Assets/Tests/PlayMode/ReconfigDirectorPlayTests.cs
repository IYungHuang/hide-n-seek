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
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Holding, 30f, "the rooms to be apart");
            yield return null;
            AssertGapsAre(ReconfigRules.SpreadGap);
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Idle, 30f, "the rooms to close");
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(1, game.Reconfig.Done);
            AssertAllHome();
        }

        [UnityTest]
        public IEnumerator FloorOneHasNoDirector()
        {
            yield return LoadFloor(1);
            Assert.IsNull(GrayboxGame.Instance.Reconfig);
        }

        public static ulong[] Seeds => new ulong[] { 11UL, 12UL, 13UL, 14UL, 15UL };

        [UnityTest]
        public IEnumerator EveryLayoutSpreadsEvenly([ValueSource(nameof(Seeds))] ulong seed)
        {
            GrayboxBootstrap.SeedOverride = seed;
            yield return LoadFloor(3);
            GrayboxGame game = GrayboxGame.Instance;
            Time.timeScale = 4f;
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Holding, 30f, "the rooms to be apart");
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
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Holding, 30f, "the move to finish after the pause");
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
            while (game.Reconfig.Phase != ReconfigPhase.Holding && game.Reconfig.IsApart)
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
            yield return Until(() => game.Reconfig.Done == 1, 60f, "the first move to close");
            float closedAt = Time.time;
            yield return Until(() => game.Reconfig.Phase == ReconfigPhase.Warning, 200f, "the second warning");
            Assert.AreEqual(ReconfigRules.NextDelay - ReconfigRules.WarningSeconds, Time.time - closedAt, 0.6f);
        }
    }
}
