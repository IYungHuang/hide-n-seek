using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>The per-floor counters and the playtest CSV (written to a scratch path, never the real save folder).</summary>
    public class FloorMetricsPlayTests : GrabArenaTests
    {
        [SetUp]
        public void FreshFile()
        {
            Assert.IsNotNull(FloorMetricsLog.PathOverride, "PlayModeSetUp points the log at a scratch file");
            if (File.Exists(FloorMetricsLog.FilePath))
            {
                File.Delete(FloorMetricsLog.FilePath);
            }
        }

        [UnityTest]
        public IEnumerator EnteringRoomsCounts()
        {
            yield return Arena();
            oni.enabled = false;
            yield return Seconds(0.3f);
            int before = game.Stats.RoomsEntered;
            Assert.GreaterOrEqual(before, 1, "the room the player stands in counts");

            Room here = game.Map.Nearest(rig.transform.position);
            Room next = here.Neighbors[0];
            Teleport(rig.Controller, next.Center + new Vector3(0f, -0.9f, 0f));
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            Assert.AreEqual(before + 1, game.Stats.RoomsEntered);

            Teleport(rig.Controller, here.Center + new Vector3(0f, -0.9f, 0f));
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            Assert.AreEqual(before + 1, game.Stats.RoomsEntered, "going back to a room already seen adds nothing");
        }

        [UnityTest]
        public IEnumerator AGrabAndAnEscapeAreCounted()
        {
            yield return Arena();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            Assert.AreEqual(1, game.Stats.Grabs);
            input.Current.MoveY = -1f;
            input.Current.Sprint = true;
            yield return Until(() => !rig.Grab.IsBusy, 2.6f);
            Assert.IsFalse(rig.Grab.IsBusy);
            Assert.AreEqual(1, game.Stats.Grabs);
            Assert.AreEqual(1, game.Stats.Escapes);
            Assert.AreEqual(0, game.Stats.ItemEscapes);
            Assert.AreEqual(0, game.Stats.Knockdowns);
        }

        [UnityTest]
        public IEnumerator AKnockdownIsCounted()
        {
            yield return Arena();
            rig.Grab.Begin(oni, 0f);
            yield return Until(() => rig.Grab.IsKnockedDown, 3.5f);
            Assert.IsTrue(rig.Grab.IsKnockedDown);
            Assert.AreEqual(1, game.Stats.Knockdowns);
            Assert.AreEqual(0, game.Stats.Escapes);
        }

        [UnityTest]
        public IEnumerator AFlingIsCounted()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Stalker);
            Stand(rig, 1f, 0f);
            Room here = game.Map.Nearest(oni.transform.position);
            oni.LastIntent = new OniIntent { State = OniState.Patrol, NextRoom = RoomMap.ToId(here.Neighbors[0]) };
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            yield return Until(() => rig.Grab.LastFlung, 3f);
            Assert.IsTrue(rig.Grab.LastFlung);
            Assert.AreEqual(1, game.Stats.Flings);
            Assert.AreEqual(0, game.Stats.Knockdowns);
        }

        [UnityTest]
        public IEnumerator AnItemUseIsCounted()
        {
            yield return Arena();
            oni.enabled = false;
            rig.Inventory.Slots[0] = PickupType.MedicalInjector;
            rig.UseTacticalItem();
            Assert.AreEqual(1, game.Stats.ItemsUsed);

            rig.UseTacticalItem();
            Assert.AreEqual(1, game.Stats.ItemsUsed, "an empty belt uses nothing");

            rig.Inventory.Slots[0] = PickupType.DoorJammer;
            rig.UseTacticalItem();
            Assert.AreEqual(1, game.Stats.ItemsUsed, "a jammer with no door in reach is not spent");
        }

        [UnityTest]
        public IEnumerator AnItemEscapeCountsAsBothAnEscapeAndAUse()
        {
            yield return Arena();
            rig.Inventory.Slots[0] = PickupType.TacticalFlashlight;
            rig.Grab.Begin(oni, 0f);
            rig.UseTacticalItem();
            Assert.IsFalse(rig.Grab.IsBusy);
            Assert.AreEqual(1, game.Stats.Escapes);
            Assert.AreEqual(1, game.Stats.ItemEscapes);
            Assert.AreEqual(1, game.Stats.ItemsUsed);
        }

        [UnityTest]
        public IEnumerator AnUnwritablePathDoesNotThrow()
        {
            string saved = FloorMetricsLog.PathOverride;
            try
            {
                // A directory where the file should be: opening it for append fails.
                FloorMetricsLog.PathOverride = Application.temporaryCachePath;
                LogAssert.Expect(LogType.Warning, new Regex("playtest-metrics|Metrics|指標|metrics"));
                bool ok = true;
                Assert.DoesNotThrow(() => ok = FloorMetricsLog.Append(FloorMetricsCsv.Header, "row"));
                Assert.IsFalse(ok);
            }
            finally
            {
                FloorMetricsLog.PathOverride = saved;
            }

            yield return null;
        }

        private static string[] Lines()
        {
            return File.Exists(FloorMetricsLog.FilePath) ? File.ReadAllLines(FloorMetricsLog.FilePath) : new string[0];
        }

        private static string Cell(string[] lines, int row, string column)
        {
            return lines[row].Split(',')[System.Array.IndexOf(lines[0].Split(','), column)];
        }

        [UnityTest]
        public IEnumerator AClearWritesOneClearedRow()
        {
            yield return Arena();
            oni.enabled = false;
            yield return Seconds(0.5f);
            game.Win();
            string[] lines = Lines();
            Assert.AreEqual(2, lines.Length, "a header and one row");
            Assert.AreEqual(FloorMetricsCsv.Header, lines[0]);
            Assert.AreEqual("cleared", Cell(lines, 1, "outcome"));
            Assert.AreEqual("1", Cell(lines, 1, "floor"));
            Assert.AreEqual("1", Cell(lines, 1, "players"));

            game.PickPerk(0);
            Assert.IsTrue(game.AdvanceFromIntermission());
            yield return Seconds(0.3f);
            Assert.AreEqual(2, Lines().Length, "leaving the intermission adds no row");
        }

        [UnityTest]
        public IEnumerator ADeathThenResetWritesOneRow()
        {
            yield return Arena();
            oni.enabled = false;
            yield return Seconds(0.5f);
            game.OnPlayerDown(rig, "test");
            game.ResetRound();
            yield return Seconds(0.3f);
            string[] lines = Lines();
            Assert.AreEqual(2, lines.Length, "died once, never also abandoned");
            Assert.AreEqual("died", Cell(lines, 1, "outcome"));
        }

        [UnityTest]
        public IEnumerator ResetMidFloorWritesAbandoned()
        {
            yield return Arena();
            oni.enabled = false;
            yield return Seconds(0.5f);
            game.ResetRound();
            string[] lines = Lines();
            Assert.AreEqual(2, lines.Length);
            Assert.AreEqual("abandoned", Cell(lines, 1, "outcome"));

            game.ResetRound();
            Assert.AreEqual(2, Lines().Length, "a floor that has not been played yet writes nothing");
        }

        [UnityTest]
        public IEnumerator ACoopClearWritesOneClearedRow()
        {
            yield return Arena(2);
            oni.enabled = false;
            yield return Seconds(0.5f);
            game.Stats.AddGrab();
            game.OnPlayerDown(game.Players[1], "test");
            Assert.AreEqual(0, Lines().Length, "one player is still in the maze");
            game.PlayerEscaped(game.Players[0]);
            string[] lines = Lines();
            Assert.AreEqual(2, lines.Length);
            Assert.AreEqual("cleared", Cell(lines, 1, "outcome"));
            Assert.AreEqual("2", Cell(lines, 1, "players"));
            Assert.AreEqual("1", Cell(lines, 1, "grabs"));
        }

        [UnityTest]
        public IEnumerator TheMenuAloneWritesNothing()
        {
            GrayboxBootstrap.SkipMenu = false;
            try
            {
                yield return Load(1);
                game = GrayboxGame.Instance;
                Assert.AreEqual(MatchPhase.ModeSelect, game.Flow.Phase);
                yield return Seconds(0.5f);
                game.SelectPlayers(1);
                yield return Seconds(0.5f);
                game.BackToMenu();
                yield return Seconds(0.3f);
                Assert.AreEqual(0, Lines().Length, "menu and preview time is not a played floor");
            }
            finally
            {
                GrayboxBootstrap.SkipMenu = true;
            }
        }
    }
}
