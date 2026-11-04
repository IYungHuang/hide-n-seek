using System.Globalization;
using System.Threading;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    /// <summary>Per-floor counters and the playtest CSV row.</summary>
    public class FloorMetricsTests
    {
        static FloorMetricsContext Context() => new FloorMetricsContext
        {
            Timestamp = "2026-10-29T12:00:00Z",
            RunSeed = 42UL,
            Floor = 3,
            Difficulty = "normal",
            Players = 2,
        };

        [Test]
        public void RoomsCountOnce()
        {
            FloorStats stats = new FloorStats();
            stats.EnterRoom(3);
            stats.EnterRoom(3);
            stats.EnterRoom(5);
            Assert.AreEqual(2, stats.RoomsEntered);
        }

        [Test]
        public void ResetClearsEverything()
        {
            FloorStats stats = new FloorStats();
            stats.Tick(5f);
            stats.AddChase();
            stats.AddSpikeHit();
            stats.AddItem();
            stats.EnterRoom(1);
            stats.AddItemUsed();
            stats.AddGraze();
            stats.AddGrab();
            stats.AddKnockdown();
            stats.AddEscape(true);
            stats.AddFling();
            stats.AddShove();
            stats.SetOutcome(FloorOutcome.Cleared);
            stats.Reset();

            Assert.AreEqual(0f, stats.Seconds);
            Assert.AreEqual(0, stats.Chases + stats.SpikeHits + stats.ItemsCollected);
            Assert.AreEqual(0, stats.RoomsEntered + stats.ItemsUsed + stats.Grazes + stats.Grabs);
            Assert.AreEqual(0, stats.Knockdowns + stats.Escapes + stats.ItemEscapes + stats.Flings + stats.Shoves);
            Assert.AreEqual(FloorOutcome.None, stats.Outcome);
            stats.EnterRoom(1);
            Assert.AreEqual(1, stats.RoomsEntered, "the room set is cleared too");
        }

        [Test]
        public void OutcomeIsSetOnce()
        {
            FloorStats stats = new FloorStats();
            stats.SetOutcome(FloorOutcome.Died);
            stats.SetOutcome(FloorOutcome.Abandoned);
            Assert.AreEqual(FloorOutcome.Died, stats.Outcome);
        }

        [Test]
        public void EscapeByItemCountsBoth()
        {
            FloorStats stats = new FloorStats();
            stats.AddEscape(false);
            stats.AddEscape(true);
            Assert.AreEqual(2, stats.Escapes);
            Assert.AreEqual(1, stats.ItemEscapes);
        }

        [Test]
        public void HeaderHasTwentyEightColumns()
        {
            Assert.AreEqual(28, FloorMetricsCsv.Header.Split(',').Length);
        }

        [Test]
        public void AFallIsCountedAndWrittenAsItsOwnOutcome()
        {
            FloorStats stats = new FloorStats();
            stats.Tick(30f);
            stats.AddFall();
            stats.SetOutcome(FloorOutcome.Fell);
            string[] header = FloorMetricsCsv.Header.Split(',');
            string[] row = FloorMetricsCsv.Row(stats, Context()).Split(',');
            Assert.AreEqual("fell", row[System.Array.IndexOf(header, "outcome")]);
            Assert.AreEqual("1", row[System.Array.IndexOf(header, "falls")]);
            stats.Reset();
            Assert.AreEqual(0, stats.Falls);
        }

        [Test]
        public void ObservedSecondsAreCountedApartFromPlaySeconds()
        {
            FloorStats stats = new FloorStats();
            stats.Tick(10f);
            stats.TickObserved(4.5f);
            string[] header = FloorMetricsCsv.Header.Split(',');
            string[] row = FloorMetricsCsv.Row(stats, Context()).Split(',');
            Assert.AreEqual("10.0", row[System.Array.IndexOf(header, "seconds")]);
            Assert.AreEqual("4.5", row[System.Array.IndexOf(header, "observed_seconds")]);
            stats.Reset();
            Assert.AreEqual(0f, stats.ObservedSeconds);
        }

        [Test]
        public void ARowMatchesTheHeader()
        {
            FloorStats stats = new FloorStats();
            stats.Tick(12.5f);
            stats.EnterRoom(1);
            stats.EnterRoom(2);
            stats.AddGrab();
            stats.AddGrab();
            stats.AddEscape(false);
            stats.SetOutcome(FloorOutcome.Cleared);

            string[] header = FloorMetricsCsv.Header.Split(',');
            string[] row = FloorMetricsCsv.Row(stats, Context()).Split(',');
            Assert.AreEqual(header.Length, row.Length);
            Assert.AreEqual("2026-10-29T12:00:00Z", row[System.Array.IndexOf(header, "timestamp")]);
            Assert.AreEqual("42", row[System.Array.IndexOf(header, "run_seed")]);
            Assert.AreEqual("3", row[System.Array.IndexOf(header, "floor")]);
            Assert.AreEqual("normal", row[System.Array.IndexOf(header, "difficulty")]);
            Assert.AreEqual("2", row[System.Array.IndexOf(header, "players")]);
            Assert.AreEqual("cleared", row[System.Array.IndexOf(header, "outcome")]);
            Assert.AreEqual("2", row[System.Array.IndexOf(header, "rooms_entered")]);
            Assert.AreEqual("2", row[System.Array.IndexOf(header, "grabs")]);
            Assert.AreEqual("1", row[System.Array.IndexOf(header, "escapes")]);
            Assert.AreEqual("100", row[System.Array.IndexOf(header, "score")]);
        }

        [Test]
        public void SecondsUseAnInvariantDot()
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                FloorStats stats = new FloorStats();
                stats.Tick(12.5f);
                string[] header = FloorMetricsCsv.Header.Split(',');
                string[] row = FloorMetricsCsv.Row(stats, Context()).Split(',');
                Assert.AreEqual("12.5", row[System.Array.IndexOf(header, "seconds")]);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }

        [Test]
        public void TheScoreIsUnchanged()
        {
            FloorStats plain = new FloorStats();
            FloorStats busy = new FloorStats();
            foreach (FloorStats s in new[] { plain, busy })
            {
                s.Tick(150f);
                s.AddChase();
                s.AddSpikeHit();
                s.AddItem();
            }

            busy.EnterRoom(1);
            busy.AddItemUsed();
            busy.AddGraze();
            busy.AddGrab();
            busy.AddKnockdown();
            busy.AddEscape(true);
            busy.AddFling();
            busy.AddShove();
            Assert.AreEqual(Debrief.Score(plain, null), Debrief.Score(busy, null));
            Assert.AreEqual(100f - 12f - 10f - 15f + 3f, Debrief.Score(busy, null));
        }

        /// <summary>Playtest 2026-10-29: tuning needs to know which oni held the player.</summary>
        [Test]
        public void GrabsAndEscapesAreCountedPerStyle()
        {
            var stats = new FloorStats();
            stats.AddGrab(GrabStyle.Pin);
            stats.AddGrab(GrabStyle.Pin);
            stats.AddGrab(GrabStyle.Drag);
            stats.AddEscape(false, GrabStyle.Drag);
            Assert.AreEqual(3, stats.Grabs);
            Assert.AreEqual(2, stats.GrabsBy(GrabStyle.Pin));
            Assert.AreEqual(1, stats.EscapesBy(GrabStyle.Drag));
            Assert.AreEqual(0, stats.EscapesBy(GrabStyle.Pin));
            string[] header = FloorMetricsCsv.Header.Split(',');
            string[] row = FloorMetricsCsv.Row(stats, new FloorMetricsContext()).Split(',');
            Assert.AreEqual("2", row[System.Array.IndexOf(header, "grabs_heavy")]);
            Assert.AreEqual("1", row[System.Array.IndexOf(header, "escapes_light")]);
            stats.Reset();
            Assert.AreEqual(0, stats.GrabsBy(GrabStyle.Pin));
        }
    }
}
